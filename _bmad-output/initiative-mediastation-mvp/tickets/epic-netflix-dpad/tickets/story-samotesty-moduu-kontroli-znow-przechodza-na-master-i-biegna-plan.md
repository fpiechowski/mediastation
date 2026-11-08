---
title: 'Samotesty modułu kontroli znów przechodzą na master i biegną przy każdym scaleniu zmiany w tools/'
type: 'chore'
ticket: '37'
created: '2026-11-08'
status: 'built'
baseline_revision: 'ed6be2c228df7161e697ee7700e16c419097ac09'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Na `master` (`ed6be2c`) `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` kończą się kodem 1: `single-source` liczy zaślepki funkcji modułu w samotestach `check-dpad-title-steps.ps1` (`Note`, `Add-Jsonl`) i `check-watch-keys-prompt.ps1` (`Note`, `Add-Jsonl`, `Wait-For`, `Get-RunEntries`, `Send-Key`, `Save-Evidence`), a `lock-callers` nie zna `Stop-NotStarted` z `bug23-monitor.ps1:1584`. Strażnika nic nie uruchamia przy scaleniu (retro R6, P2, A18; DW-140).

**Approach:** Droga 1 z retro: strażnik rozpoznaje samotesty z jednej listy (`tools/check-self-test-stubs.psd1`: plik → nazwy, które wolno mu zaślepić) i nie liczy tylko tych nazw w tych plikach; zwykły skrypt z kopią i samotest z nazwą spoza listy dalej dają problem, a wpis listy bez pokrycia w pliku też (lista nie zostaje martwym wyjątkiem). `lock-callers` przyjmuje jako zatrzymanie nazwaną listę funkcji (`Stop-CouldNotRun`, `Stop-NotStarted`), a każda definicja takiej funkcji w `tools/*.ps1` musi mieć `exit` albo `throw`. Nowa pozycja `merge_checks` uruchamia oba samotesty w 5.1 i 7; DW-140 dostaje aktualizację.

</intent-contract>

## Implementation Notes

Oneshot: zmiana ~80 linii w dwóch samotestach, jednym nowym pliku danych, jednej linii TOML i jednej aktualizacji DW; nie ma kodu produktu.

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), Windows PowerShell 5.1.26100.9711, pwsh 7.6.9.

Decyzja (2026-11-08 (auto)): droga 1 (lista w jednym miejscu), nie droga 2. Droga 2 (samotesty importują moduł i nadpisują tylko to, co muszą) nie usuwa problemu: nadpisanie to nadal `function Note` w pliku, więc `single-source` liczyłby je tak samo, chyba że nadpisanie szłoby obejściem AST (`Set-Item function:`), czyli osłabieniem strażnika. Lista zamiast znacznika w pliku, bo znacznik mógłby dopisać dowolny skrypt `tools/check-*.ps1`, a zmiana listy jest widoczna w jednym miejscu i w diffie. Plik `.psd1`, bo czytają go oba samotesty (`Import-PowerShellDataFile`, jest w 5.1 i 7); pozycja `merge_checks` wymienia go osobno, bo nie pasuje do `tools/*.ps1`.

Pliki: `tools/check-self-test-stubs.psd1` (nowy: lista samotestów i ich zaślepek), `tools/check-checks-module.ps1` (`Get-ModuleCopies` z `-Allowed`, przypadek `self-test-stubs` dla martwych wpisów listy, sondy `single-source-rule`, nazwana lista `$stopCommands` w `Test-StopsRun`, przypadek `stop-functions`: każda definicja funkcji z listy w `tools/*.ps1` ma `exit` albo `throw`, a każda nazwa jest gdzieś zdefiniowana; dwie nowe sondy `lock-callers-rule`), `tools/check-run-entries.ps1` (`single-source` pomija plik, któremu lista daje `Get-RunEntries`), `_bmad/custom/fp-orchestrator.toml` (czwarta pozycja `merge_checks`), `deferred-work.md` (DW-140: linia `Update`, status zostaje `open`).

Dodatek ponad `verify` (2026-11-08 (auto)): `stop-functions` pilnuje, żeby rozszerzenie listy zatrzymań nie osłabiło strażnika: funkcja o nazwie z listy, która nie wychodzi, sama jest problemem. Samotesty z listy (`check-dpad-title-steps.ps1`, `check-watch-keys-prompt.ps1`) są bez zmian, więc pozycja 3 `merge_checks` (`web/`) nie dotyczy.

Wyniki weryfikacji (UM760, 2026-11-08):
- Przed zmianą: `check-checks-module.ps1` kod 1 (`single-source`: 8 definicji w obu samotestach; `lock-callers`: `bug23-monitor.ps1:1583`), `check-run-entries.ps1` kod 1 (`single-source`: `check-watch-keys-prompt.ps1`).
- Po zmianie: `check-checks-module.ps1` kod 0 w 5.1 i w 7 (42 PASS, w tym `single-source`, `self-test-stubs`, `single-source-rule`, `lock-callers`, `stop-functions`, `lock-callers-rule`); `check-run-entries.ps1` kod 0 w 5.1 i w 7 (24 PASS).
- Przypadek negatywny (`tools/check-zz-negative.ps1` z `function Note`, `function Get-RunEntries` i `$r = Wait-ForegroundLock` + `Write-Host go`, potem usunięty): `check-checks-module.ps1` kod 1 w 5.1 i w 7 z `single-source` (`check-zz-negative.ps1:1 Note`, `:2 Get-RunEntries`) i `lock-callers` (`check-zz-negative.ps1:3`); `check-run-entries.ps1` kod 1 w 5.1 i w 7 z `single-source`.
- Drugi przypadek negatywny (lista z dopisanym `Send-Key` dla `check-dpad-title-steps.ps1` i tymczasowy skrypt z `function Stop-NotStarted` bez `exit`, potem przywrócone): kod 1 z `self-test-stubs` i `stop-functions`.
- `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `bug23-monitor.ps1 -SelfTest` w 5.1: kod 0.
- `tomllib`: plik się parsuje, 4 pozycje `merge_checks`.
- `dotnet test` (przed łatkami review, które dotknęły tylko `tools/` i TOML; `src/` i `tests/` bez zmian): 2711 testów, 0 niepowodzeń, kod 0; DW-149 tym razem nie wystąpił, więc nic nie jest wykluczone.

Łatki po review (2026-11-08): `Get-StaleStubs` i `Get-LooseStopDefinitions` wydzielone z pętli, z sondami `self-test-stubs-rule` (4 listy) i `stop-functions-rule` (7 źródeł); `stop-functions` liczy tylko `exit`/`throw` wśród własnych instrukcji ciała funkcji, nie w `if`, `try` ani bloku skryptu; nagłówek `.psd1` opisuje format klucza (`check-netflix-dpad/<name>` dla podfolderu); pozycja `merge_checks` wymienia cztery polecenia wprost. Po łatkach: `check-checks-module.ps1` kod 0 w 5.1 i w 7 (44 PASS), `check-run-entries.ps1` kod 0 w 5.1 i w 7 (24 PASS); oba przypadki negatywne powtórzone z tym samym wynikiem (drugi z `Stop-NotStarted`, którego `exit` stoi tylko w `if`); pozostałe cztery samotesty kod 0; TOML 4 pozycje.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `pwsh -NoProfile -File tools/check-checks-module.ps1` -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0
- Przypadek negatywny: tymczasowy `tools/check-zz-negative.ps1` z `function Note {}`, `function Get-RunEntries {}` i `$r = Wait-ForegroundLock` bez zatrzymania, potem usunięty -- expected: `check-checks-module.ps1` kod 1 z `single-source` i `lock-callers`, `check-run-entries.ps1` kod 1 z `single-source`
- `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/bug23-monitor.ps1 -SelfTest` w 5.1 -- expected: kod 0
- Parser TOML (`python -c "import tomllib; tomllib.load(open('_bmad/custom/fp-orchestrator.toml','rb'))"`) -- expected: bez błędu, 4 pozycje `merge_checks`
- `dotnet test` (obecna pozycja `merge_checks`) -- expected: zielono; jedyny dopuszczalny czerwony to `Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` (DW-149, naprawia 7.38)
- Pozycja 3 `merge_checks` (kontrola D-pada, `web/`) nie dotyczy: gałąź nie zmienia plików, które wymienia.

## Review Triage Log

### 2026-11-08 — Review pass
- verdicts: 19 findings — high 0, medium 0, low 16, false 3, maybe-false 0
- findings:
  - `[low]` `[patch]` (blind 1) Klucze `.psd1` dla plików z `check-netflix-dpad/` mają inną postać, a nagłówek tego nie mówi; `check-run-entries.ps1` czyta tylko `tools/*.ps1` — dziś żaden wpis nie dotyczy podfolderu, a zakres `check-run-entries.ps1` jest sprzed zmiany; poprawka: nagłówek `.psd1` opisuje format klucza.
  - `[low]` `[reject]` (blind 2) Lista ufa nazwom, nie treści: samotest z listy może mieć pełną kopię, nic nie sprawdza, że plik jest samotestem — to cecha drogi „lista w jednym miejscu”, którą ticket dopuszcza; wejście na listę jest widoczne w jednym pliku i w diffie, a sprawdzanie treści zaślepek dodałoby nową regułę bez wskazanej szkody w codziennej pracy.
  - `[low]` `[patch]` (blind 3) `stop-functions` przyjmuje `exit`/`throw` gdziekolwiek w ciele, łączy definicje z wszystkich plików i nie skanuje modułu — część o położeniu `exit` prawdziwa (grupa z edge 3): liczą się już tylko własne instrukcje ciała; łączenie definicji jak edge 1–2 (odrzucone niżej); moduł nie może mieć `exit` (`module-has-no-exit`), a funkcja zatrzymania przeniesiona do modułu dałaby głośne „defined nowhere”, czyli poprawne zachowanie.
  - `[low]` `[patch]` (blind 4) Nowe reguły `self-test-stubs` i `stop-functions` bez sond na krótkich źródłach (grupa z verification-gap 1–2): dodane `self-test-stubs-rule` i `stop-functions-rule`.
  - `[low]` `[reject]` (blind 5) Sekcja Verification planu bez drugiego przypadku negatywnego i bez wyniku `dotnet test` — poprawka to edycja planu tej budowy; oba wyniki są w Implementation Notes i w Auto Run Result.
  - `[low]` `[reject]` (blind 6) Plan podaje `bug23-monitor.ps1:1584`, ticket `:1583` — poprawka to edycja planu (w `<intent-contract>`); 1584 to linia `Stop-NotStarted`, 1583 wywołanie `Wait-ForegroundLock`, to samo miejsce.
  - `[false]` `[reject]` (blind 7) Frontmatter deklaruje review bez śladu — w chwili przeglądu review trwał; ten wpis i Auto Run Result to jego ślad.
  - `[false]` `[reject]` (blind 8) Lista zatrzymań powtórzona w trzech miejscach i kopie `Stop-CouldNotRun` bez wpisu DW — nagłówek i komentarz opisują jedną listę `$stopCommands`; różne komunikaty `Stop-CouldNotRun` („could not run” / „not applicable”) są celowe w poszczególnych kontrolach, a każda kopia ma teraz sprawdzony `exit`.
  - `[low]` `[patch]` (blind 9) Tekst `merge_checks` niejednoznaczny („the same way”) — pozycja wymienia teraz cztery polecenia wprost; `pwsh -NoProfile -File` bez `-ExecutionPolicy` to dosłownie forma z `verify` i działa (kod 0 w 7).
  - `[low]` `[reject]` (edge 1) Skrypt wywołuje `Stop-NotStarted` bez definicji ani importu — wymaga skryptu wołającego nieistniejącą funkcję; ten sam brak był wcześniej dla `Stop-CouldNotRun`; skrypty kontroli mają `$ErrorActionPreference = 'Stop'`, więc `CommandNotFound` i tak kończy przebieg, a sprawdzanie definicji w pliku wołającym wymaga znajomości dot-source (`check-netflix-dpad/` woła funkcje z `check-netflix-dpad.ps1`), czyli więcej niż prostej poprawki.
  - `[low]` `[reject]` (edge 2) `stop-functions` sprawdza definicje łącznie, nie w pliku wołającym — ta sama przyczyna i uzasadnienie co edge 1.
  - `[low]` `[patch]` (edge 3) `exit`/`throw` tylko w gałęzi, w `try` z przechwyceniem albo w zagnieżdżonym bloku liczy się jako wyjście — `Get-LooseStopDefinitions` patrzy tylko na `$fn.Body.EndBlock.Statements`; sondy `if (...) { exit 2 }` i `try { exit 2 } catch { }` dają 1; prawdziwe definicje (wszystkie z `exit 2` na najwyższym poziomie) przechodzą.
  - `[low]` `[patch]` (verification-gap 1) `stop-functions` bez sond — `stop-functions-rule` z 7 źródłami (exit, throw, return, bez wyjścia, exit w `if`, exit w `try`, funkcja spoza listy).
  - `[low]` `[patch]` (verification-gap 2) `self-test-stubs` bez sond — `self-test-stubs-rule` z 4 listami (poprawna, nazwa spoza modułu, nazwa nie zdefiniowana w pliku, plik nieobecny).
  - `[false]` `[reject]` (intent 1) Bramka scalenia jest tylko tekstem, a tytuł mówi o każdej zmianie w `tools/` — opis ticketu zawęża wyzwalacz do `tools/*.ps1`, `tools/*.psm1`, `tools/check-netflix-dpad/`, a `merge_checks` to dokładnie mechanizm, który ticket wskazuje (`build-lead.md` wykonuje każdą pozycję).
  - `[low]` `[reject]` (intent 2) Kopia w zwykłym skrypcie udowodniona jednorazowym przebiegiem, sondy nie przechodzą przez wyszukiwanie klucza w liście — dokładnie tego wymaga `verify`; zepsute wyszukiwanie dałoby czerwony `single-source` na prawdziwym drzewie (oba samotesty mają zaślepki), a stała sonda całej ścieżki wymagałaby plików tymczasowych w `tools/`.
  - `[low]` `[reject]` (intent 3) „Rozpoznaje samotesty” znaczy „ufa liście” — ta sama przyczyna i uzasadnienie co blind 2.
  - `[low]` `[patch]` (intent 4) „Bez osłabienia” sprawdzone strukturą, `exit` gdziekolwiek w ciele — grupa z edge 3, poprawione; część o definicji w pliku wołającym jak edge 1.
  - `[low]` `[reject]` (intent 5) Rozbieżności planu (`21ea7e1` vs `ed6be2c`, 1584 vs 1583, pozostałe samotesty tylko w 5.1) — poprawka to edycja planu; `ed6be2c` to obecny `master` (brief), `verify` nie wymaga edycji dla pozostałych samotestów.

## Auto Run Result

Status: built (UM760, 2026-11-08).

Podsumowanie: oba samotesty modułu kontroli (`tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`) znów kończą się kodem 0 w Windows PowerShell 5.1 i pwsh 7. Droga 1: lista samotestów i ich zaślepek w jednym miejscu (`tools/check-self-test-stubs.psd1`); zwykły `tools/check-*.ps1` z kopią funkcji modułu dalej daje `single-source`, samotest z nazwą spoza listy też, a martwy wpis listy daje `self-test-stubs`. `lock-callers` przyjmuje nazwaną listę funkcji zatrzymania (`Stop-CouldNotRun`, `Stop-NotStarted`), a `stop-functions` wymaga, by każda ich definicja miała `exit`/`throw` wśród własnych instrukcji i by każda nazwa była gdzieś zdefiniowana. Nowa, czwarta pozycja `merge_checks` uruchamia oba samotesty w obu powłokach przy zmianie `tools/*.ps1`, `tools/*.psm1`, `tools/check-self-test-stubs.psd1` albo `tools/check-netflix-dpad/`. DW-140 ma linię `Update` i zostaje `open` do A13. Produkt bez zmian.

Pliki:
- `tools/check-self-test-stubs.psd1` — nowy: samotest → zaślepki, które wolno mu zdefiniować.
- `tools/check-checks-module.ps1` — `single-source` z listą, `self-test-stubs`, `single-source-rule`, `self-test-stubs-rule`, `$stopCommands`, `stop-functions`, `stop-functions-rule`, dwie nowe sondy `lock-callers-rule`.
- `tools/check-run-entries.ps1` — `single-source` pomija plik, któremu lista daje `Get-RunEntries`.
- `_bmad/custom/fp-orchestrator.toml` — czwarta pozycja `merge_checks`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-140: aktualizacja, status `open`.

Review: 19 zgłoszeń z 4 soczewek; 0 high, 0 medium, 16 low, 3 false. Łatki: 4 wpisy, wszystkie low (opis klucza `.psd1`; `exit`/`throw` tylko na najwyższym poziomie ciała; sondy dla dwóch nowych reguł; cztery polecenia wprost w `merge_checks`). Odroczone: brak. Odrzucone: blind 2, 5, 6, 7, 8; edge 1, 2; intent 1, 2, 3, 5, z powodami w Review Triage Log.

followup_review_recommended: false (spatchowano 0 high i 0 medium, 4 low).

Weryfikacja: szczegóły w Implementation Notes. Po łatkach `check-checks-module.ps1` 44 PASS, kod 0 w 5.1 i 7; `check-run-entries.ps1` 24 PASS, kod 0 w 5.1 i 7; przypadek negatywny z `verify` kod 1 z `single-source` i `lock-callers` (oraz `single-source` w `check-run-entries.ps1`) w obu powłokach; `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `bug23-monitor.ps1 -SelfTest` kod 0; TOML parsuje się, 4 pozycje; `dotnet test` 2711/2711. Bez żywych kontroli Netflixa i bez aplikacji MediaStation.

Ryzyka resztkowe: lista `.psd1` wyłącza nazwy, nie treść, więc pełna kopia w samoteście z listy przejdzie (pilnuje tego review zmian listy); funkcja zatrzymania wywołana w skrypcie, który jej nie definiuje, przejdzie `lock-callers` (skrypty mają `$ErrorActionPreference = 'Stop'`, więc przebieg i tak się kończy). Reguła w AGENTS.md (A13) zostaje poza wpisem.
