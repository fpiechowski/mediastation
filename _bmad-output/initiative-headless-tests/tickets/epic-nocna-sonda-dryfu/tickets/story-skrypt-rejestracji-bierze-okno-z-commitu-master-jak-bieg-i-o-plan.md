---
title: 'Skrypt rejestracji bierze okno z commitu master, jak bieg, i odmawia przy niezacommitowanym configu'
type: bugfix
ticket: '12'
created: '2026-12-23'
status: built
baseline_revision: '524723341d6881c5ca0b323ed30d43d8a12a8ee0'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-retrospective.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R4

**Problem:** `tools/register-drift-probe-task.ps1` czyta okno (`windowStart`, `windowEnd`) z pliku roboczego `<główny checkout>\tools\drift-probe.config.json`, a bieg czyta config z commitu `refs/heads/master` (`allowLocked` przez `git show`, `tonight` z drzewa biegu na tym SHA). Gdy użytkownik wpisze okno i nie zrobi commitu, zadanie startuje o nowej godzinie, a `tonight` co noc daje `fail error` (`no-window`) (retro D2, R3).

**Approach:** Bez `-ConfigPath` skrypt bierze tekst configu z `git show <sha>:tools/drift-probe.config.json`, gdzie `<sha>` to `refs/heads/master` głównego checkoutu. Gdy plik roboczy różni się od tego tekstu w kluczu, który czyta zadanie albo bieg, skrypt odmawia `REFUSED config-not-committed: <klucze>`, kod 2, i nic nie rejestruje. `-ConfigPath` z podglądem działa jak dziś.

## Boundaries & Constraints

**Always:**
- Lista kluczy (b), w tej kolejności, jako stała `$script:DriftProbeCommittedKeys`: `windowStart`, `windowEnd`, `taskTimeLimitMinutes`, `allowLocked`, `nights`. Kto czyta każdy klucz:
  - `windowStart`, `windowEnd`: wyzwalacz zadania (ten skrypt) i `tonight` (`tools/live-run/probe.ps1` :270 → `tools/drift-probe-summary.mjs` :384-386, plik z drzewa biegu na SHA `master`).
  - `taskTimeLimitMinutes`: `ExecutionTimeLimit` zadania (ten skrypt, `Get-DriftProbeTaskSettings`).
  - `allowLocked`: start biegu `-Trigger probe` (`tools/live-run/start.ps1` :468-472, `Read-LiveRunProbeConfig` w `tools/live-run/probe.ps1` :29-38).
  - `nights`: `summary` (`tools/drift-probe-summary.mjs` :393); po wpisie 11 bieg `-Trigger probe` woła `summary` na końcu, więc ten klucz czyta bieg zadania.
  - Poza listą: `devicesPath`, `devicesMarkers` (czyta tylko `-Trigger measure`, `tools/drift-probe-capture.mjs` :157-166; zadanie nie uruchamia pomiaru) i każdy inny klucz.
- Nazwa klucza porównywana z wielkością liter (`-ceq`), jak `Get-DriftProbeConfigValue`. Wartości porównywane po parsowaniu JSON (`ConvertTo-Json -Compress -Depth 5`, porównanie ordinal), więc kolejność kluczy, odstępy, końce linii i BOM nie dają różnicy. Brak klucza po jednej stronie i obecność po drugiej to różnica.
- Kolejność kontroli bez `-ConfigPath`: `no-repo` → `no-master` → `no-committed-config` → `bad-config` (tekst commitu nie jest obiektem JSON albo plik roboczy istnieje i nie jest obiektem JSON) → `config-not-committed` → `no-window`/`bad-window`/`bad-config` (okno i limit z commitu) → definicja → (`-Register`) `no-live-run` → rejestracja. Różnica pliku roboczego idzie przed kontrolą okna (verify 1: commit bez okna i plik roboczy z oknem dają `config-not-committed`).
- Brak pliku roboczego to plik bez kluczy: różnica w każdym kluczu z listy, który ma commit.
- Ref to `refs/heads/master`, ta sama wartość co `$script:LiveRunMasterRef` w `tools/live-run/start.ps1` :27 (stała skopiowana z komentarzem; przypadek self-testu czyta tekst `start.ps1` tylko do odczytu i sprawdza tę linię).
- Każde wywołanie git przez `Invoke-DriftProbeGit` (bez zmiennych `GIT_*`) albo przez seam `-Git`; SHA pełne, 40 znaków, z `git rev-parse --verify --quiet refs/heads/master^{commit}`.
- `-Register` z `-ConfigPath` jest odmową `bad-switches` na poziomie przełączników (dziś) i od tego wpisu także w `Invoke-DriftProbeTaskCommand` (tryb `Register` z niepustym `-Path`).
- Self-test buduje definicję w pamięci, używa repozytoriów git w folderze tymczasowym (bez hooków, bez szablonu, `--initial-branch`), nie woła `Register-ScheduledTask` ani `Unregister-ScheduledTask` poza shimami. Każdy nowy przypadek ma przypadek ujemny.
- Skrypt działa w PowerShell 5.1 i 7; plik zostaje ASCII.

**Never:**
- Nie zmieniać `tools/live-run.ps1`, `tools/live-run/*`, `tools/drift-probe-summary.mjs` (pliki wpisu 7.11, budowany równolegle) ani `tools/drift-probe.config.json`. Gdyby zmiana była konieczna: zapis w planie i `blocked`.
- Nie zmieniać AD-23 ani architektury (zdanie o źródle okna idzie do Winstona przez Initiative Leada, retro W3).
- Nie rejestrować zadania na ALDER, nie uruchamiać `-Register` ani `-Unregister` skryptu, nie zmieniać `live_run`.
- Nie czytać okna z pliku roboczego bez `-ConfigPath`, także nie jako zapas, gdy commit nie ma pliku.
- Nie uruchamiać `tools/run-gates.ps1`; bramkę scalenia uruchamia Epic Lead.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R4-C1 | Commit bez okna, plik roboczy z oknem | master: `windowStart`/`windowEnd` puste; plik roboczy: `01:00`/`04:00` | `REFUSED config-not-committed: windowStart, windowEnd (...)`, kod 2, brak linii `TASK`, `-Register` nie woła schedulera | Odmowa; nic nie zarejestrowane |
| R4-C2 | Commit i plik roboczy równe, z oknem | oba `02:00`/`05:00`, inny układ odstępów | `CONFIG refs/heads/master <sha>`, `TRIGGER daily at=02:00 `, ostatnia linia `NOT-REGISTERED (use -Register)`, kod 0 | Brak błędu |
| R4-C3 | Różnica tylko poza listą | plik roboczy: inny `devicesPath` (i osobno inny `devicesMarkers`) | Jak R4-C2, kod 0 | Brak odmowy |
| R4-C4 | Różnica w jednym kluczu listy | po jednym przypadku na każdy z 5 kluczy | `REFUSED config-not-committed: <ten klucz> (...)`, kod 2; szczegół wymienia tylko ten klucz | Odmowa |
| R4-C5 | Brak ref `master` | repozytorium z gałęzią `other`, bez `master` | `REFUSED no-master: ...`, kod 2 | Odmowa, plik roboczy nieczytany jako źródło |
| R4-C6 | Brak pliku w commicie | master bez `tools/drift-probe.config.json`, plik roboczy z oknem | `REFUSED no-committed-config: ...`, kod 2 | Odmowa |
| R4-C7 | Tekst commitu nie jest JSON | master: `not json` | `REFUSED bad-config: ... refs/heads/master ...`, kod 2 | Odmowa |
| R4-C8 | Plik roboczy nie jest JSON | master z oknem, plik roboczy `not json` | `REFUSED bad-config: ... working file ...`, kod 2 | Odmowa |
| R4-C9 | Brak pliku roboczego | master z oknem, pliku roboczego brak | `REFUSED config-not-committed: windowStart, windowEnd, ...` (klucze, które ma commit), kod 2 | Odmowa |
| R4-C10 | `-Register` z commitu | repozytorium z `tools/live-run.ps1` i oknem `01:00`/`04:00` w commicie i w pliku roboczym | Jeden `Register`, definicja bez problemów, wyzwalacz `01:00`, `REGISTERED MediaStation-DriftProbe`, kod 0 | Brak błędu |
| R4-C11 | `-Register` z `-ConfigPath` w poleceniu | `Invoke-DriftProbeTaskCommand -Mode Register -Path <plik>` | `REFUSED bad-switches: ...`, kod 2, scheduler bez wywołań | Odmowa |
| R4-C12 | `-ConfigPath` z podglądem | dotychczasowe przypadki R4-T1..R4-T5, R4-T8 | Bez zmiany wyniku i nazw przypadków | Jak dziś |

</intent-contract>

## Code Map

- `tools/register-drift-probe-task.ps1` -- jedyny plik kodu tego wpisu.
  - :1-51 `.SYNOPSIS`/`.DESCRIPTION`: linia :9 (godzina `windowStart` „of tools/drift-probe.config.json”), :21 („the config that the live run reads”), :26 (`-ConfigPath`), :28 (lista powodów `REFUSED`), :29 (linie wyjścia) do zmiany (d).
  - :89-153 config: `Get-DriftProbeConfigValue` (klucz `-ceq`, użyć do porównania), `Get-DriftProbeTaskSettings` (okno i limit; bez zmian), `Read-DriftProbeTaskConfig` (plik → parsowanie; wydzielić parsowanie tekstu do nowej funkcji i użyć jej dla pliku i dla tekstu commitu; komunikaty `-ConfigPath` bez zmiany).
  - :157-204 git: `Invoke-DriftProbeGit` (zwraca `{ ExitCode; Lines }`, stderr odrzucony), `Get-DriftProbeRepoRoot` z seamem `-Git` (wzór dla nowego odczytu commitu).
  - :343-393 `Invoke-DriftProbeTaskCommand`: :364-369 to miejsce zmiany (komentarz :366 i odczyt pliku roboczego :367). Odmowa `Register` + `-Path` na początku trybów innych niż `Unregister`.
  - :395-403 `Invoke-DriftProbeMain`: bez zmian logiki.
  - :634-906 `Invoke-DriftProbeTaskSelfTestCases`: :643-645 `fakeRepo` (folder z `tools\live-run.ps1`, bez git), :716-721 dwa przypadki `r4-t4-default-config-*` testują stary odczyt pliku roboczego (zastąpić), :766-783 i :811-823 przypadki `-Register` z `-Path $windowConfig` (przenieść na repozytorium git), :878-890 wzór tworzenia repozytorium git bez hooków.
  - :929-937 główna część: bez zmian.
- `tools/live-run/start.ps1` -- tylko do odczytu: :27 `$script:LiveRunMasterRef`, :419-472 odczyt SHA i `git show` configu (wzór zachowania).
- `tools/live-run/probe.ps1`, `tools/drift-probe-summary.mjs`, `tools/drift-probe-capture.mjs` -- tylko do odczytu: źródło listy kluczy (Always).
- `tools/run-all-check-selftests.ps1` :77-78 -- `$script:NamedSelfTestFiles` zawiera `register-drift-probe-task`; bez zmian (verify 5).

## Tasks & Acceptance

**Execution:**
- [x] `tools/register-drift-probe-task.ps1` -- dodać stałe `$script:DriftProbeMasterRef = 'refs/heads/master'` (komentarz: ta sama wartość co `$script:LiveRunMasterRef` w `tools/live-run/start.ps1`), `$script:DriftProbeConfigRelative = 'tools/drift-probe.config.json'` i `$script:DriftProbeCommittedKeys` (Always) -- jedno miejsce prawdy dla ref i listy (b).
- [x] `tools/register-drift-probe-task.ps1` -- wydzielić z `Read-DriftProbeTaskConfig` czyste parsowanie tekstu (`ConvertFrom-DriftProbeConfigText -Text -Source`: BOM zdjęty, pusty tekst, nie-JSON i nie-obiekt dają `bad-config` z nazwą źródła); `Read-DriftProbeTaskConfig` daje te same komunikaty co dziś -- wspólna ścieżka dla pliku i commitu, przypadki `-ConfigPath` bez zmian.
- [x] `tools/register-drift-probe-task.ps1` -- dodać `Get-DriftProbeCommittedConfig -RepoRoot -Git` (SHA z `rev-parse --verify --quiet`, potem `show <sha>:tools/drift-probe.config.json`, linie złączone `\n`; wynik `{ Ok; Reason; Detail; Sha; Text }` z powodami `no-master`, `no-committed-config`) i czystą `Get-DriftProbeConfigDifferences -Committed -Working` (lista kluczy z `$script:DriftProbeCommittedKeys`, kolejność listy) -- źródło okna = commit, różnica = odmowa.
- [x] `tools/register-drift-probe-task.ps1` -- w `Invoke-DriftProbeTaskCommand` przy pustym `-Path`: kolejność kontroli z Always; okno i limit z obiektu commitu (`Get-DriftProbeTaskSettings`); przed liniami definicji linia `CONFIG refs/heads/master <sha>: tools/drift-probe.config.json`. Przy niepustym `-Path` w trybie `Register`: `REFUSED bad-switches: -ConfigPath is only for the print mode (no other switch)`, kod 2. Komentarz przy odczycie mówi prawdę (d) -- (a), (b), (c).
- [x] `tools/register-drift-probe-task.ps1` -- pomoc: `.DESCRIPTION` (:9, :21, :26) mówi, że okno pochodzi z commitu `refs/heads/master` głównego checkoutu, jak w biegu, a różnica pliku roboczego w kluczach listy daje odmowę; lista powodów `REFUSED` ma `no-master`, `no-committed-config`, `config-not-committed`; linie wyjścia mają `CONFIG` -- (d).
- [x] `tools/register-drift-probe-task.ps1` -- self-test: funkcja pomocnicza tworzy repozytorium git w `$Temp` (`init --initial-branch=<gałąź>`, `init.templateDir` i `core.hooksPath` na pusty folder, `user.name`/`user.email`/`commit.gpgsign=false` przez `-c`), zapisuje commitowany tekst configu i opcjonalnie `tools\live-run.ps1`, robi commit, potem zapisuje plik roboczy (albo go usuwa). Przypadki z macierzy, nazwy:
  - `r12-commit-without-window-working-with-window-is-refused` (R4-C1, wydruk i `-Register` z fałszywym schedulerem: 0 wywołań);
  - `r12-commit-equals-working-prints-the-commit-window` (R4-C2);
  - `r12-difference-outside-the-list-is-not-refused-devicesPath`, `r12-difference-outside-the-list-is-not-refused-devicesMarkers` (R4-C3);
  - `r12-difference-in-<klucz>-is-refused` dla każdego z 5 kluczy (R4-C4);
  - `r12-no-master-is-refused` (R4-C5); `r12-no-committed-config-is-refused` (R4-C6);
  - `r12-committed-config-not-json-is-refused` (R4-C7); `r12-working-config-not-json-is-refused` (R4-C8); `r12-missing-working-file-is-refused` (R4-C9);
  - `r12-register-reads-the-commit` (R4-C10); `r12-register-with-config-path-is-refused` (R4-C11);
  - `r12-ref-is-the-ref-of-the-live-run` (tekst `tools/live-run/start.ps1` ma `$script:LiveRunMasterRef = 'refs/heads/master'` i stała skryptu ma tę wartość);
  - `r12-key-list-is-the-list-of-the-plan` (stała ma dokładnie 5 kluczy z Always, w tej kolejności);
  - `r12-differences-rule-judges-short-inputs` (czysta funkcja na obiektach w pamięci: równe → 0, inna kolejność kluczy → 0, `WindowStart` zamiast `windowStart` po stronie roboczej → różnica w `windowStart`, klucz tylko po jednej stronie → różnica).
  -- verify 1, 2, 4.
- [x] `tools/register-drift-probe-task.ps1` -- self-test: zastąpić `r4-t4-default-config-is-the-main-checkout-one` i `r4-t4-default-config-missing-in-the-main-checkout` (stary odczyt pliku roboczego) przypadkami r12; przenieść przypadki `-Register` (`r4-t6-register-calls-the-scheduler-once`, `r4-t6-register-refuses-a-bad-definition`, `r4-t6-register-failure-is-an-error`, `r4-t6-main-wires-the-switches`, shimy `r4-t6-real-seam-runs-on-shims-register`) na repozytorium git z oknem `01:00`/`04:00` i `tools\live-run.ps1` (z `-Path ''`), a `r4-t6-register-without-live-run-is-refused` na repozytorium git z oknem bez `tools\live-run.ps1`. Nazwy i asercje przypadków zostają. Przypadki wydruku z `-ConfigPath` (R4-T1..R4-T5, R4-T8) zostają bez zmiany -- verify 4.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/tickets/story-skrypt-rejestracji-bierze-okno-z-commitu-master-jak-bieg-i-o-plan.md` -- zapisać w `## Verification` komendy, kody wyjścia, SHA commitu i wynik mutacji -- dowód dla Epic Leada (etap weryfikacji wyłączony).

**Acceptance Criteria:**
- R4: WHEN `tools/register-drift-probe-task.ps1` runs without `-ConfigPath` and the working file differs from the commit `refs/heads/master` in a key of the list, the script shall print `REFUSED config-not-committed: <keys>` and exit 2.
- R4: WHEN the script refuses with `config-not-committed`, `no-master` or `no-committed-config` in the mode `-Register`, the script shall register no task.
- R4: WHEN the working file and the commit are equal in every key of the list, the script shall print the trigger hour of the commit and end with `NOT-REGISTERED (use -Register)`, exit 0.
- R4: WHEN the help of the script is printed (`Get-Help`), the help shall say that the window comes from the commit `refs/heads/master` of the main checkout, and the list of `REFUSED` reasons shall have `config-not-committed`.
- R4: WHEN the source of the window in the code is changed back to the working file (mutation), the self-test case `r12-commit-without-window-working-with-window-is-refused` shall print `CASE FAIL` and the self-test shall exit 1.
- R4: WHEN `tools/register-drift-probe-task.ps1 -SelfTest` runs in Windows PowerShell 5.1 and in PowerShell 7, each run shall print `SELFTEST PASS` and exit 0.
- R4: WHEN the dev stage ends, the task `MediaStation-DriftProbe` shall not be registered on ALDER.

## Implementation Notes

Etap dev (2026-12-23, maszyna ALDER), jedyny plik kodu: `tools/register-drift-probe-task.ps1`, commit `a07abe1e3ab32a214b30cd1a5e2036da08beb3c0`.
- Kod: stałe `$script:DriftProbeMasterRef`, `$script:DriftProbeConfigRelative`, `$script:DriftProbeCommittedKeys` (5 kluczy z Always, kolejność listy); `ConvertFrom-DriftProbeConfigText` (czyste parsowanie, wspólne dla pliku i commitu; `Read-DriftProbeTaskConfig` ma te same komunikaty `the config file ...`); `Get-DriftProbeKeyJson` i `Get-DriftProbeConfigDifferences` (porównanie `-ceq` po nazwie klucza, wartości jako `ConvertTo-Json -Compress -Depth 5`, brak klucza = tekst `(missing)`); `Get-DriftProbeCommittedConfig` (`rev-parse --verify --quiet refs/heads/master^{commit}`, potem `git show <sha>:tools/drift-probe.config.json`, przez `Invoke-DriftProbeGit` albo seam `-Git`).
- `Invoke-DriftProbeTaskCommand`: bez `-Path` kolejność `no-repo` → `no-master` → `no-committed-config` → `bad-config` (commit, potem plik roboczy) → `config-not-committed` → `no-window`/`bad-window`/`bad-config` z commitu → definicja; linia `CONFIG refs/heads/master <sha>: tools/drift-probe.config.json` przed `TASK`. Tryb `Register` z niepustym `-Path` daje `REFUSED bad-switches` od razu (przed odczytem repozytorium). `-ConfigPath` z podglądem bez zmiany.
- Pomoc (`.DESCRIPTION`): źródło okna to commit `refs/heads/master`, lista powodów `REFUSED` i linia `CONFIG` (d).
- Self-test: `New-DriftProbeTestRepo` (repozytorium git w `$Temp`, bez hooków i szablonu), `Invoke-DriftProbeCommitSourceCases` z 19 przypadkami `r12-*`; dwa przypadki `r4-t4-default-config-*` zastąpione przez r12; przypadki `-Register` (r4-t6, shimy `r4-t6-real-seam-runs-on-shims-register`) przeniesione na repozytoria git (`Invoke-DriftProbeShimSeamCases` nie ma już parametru `-WindowConfig`, woła `-Path ''`).
- Odstępstwo od listy zadań (konieczne): przypadek `r4-t2-no-window-register-registers-nothing` też przeniesiony na repozytorium git z pustym oknem w commicie (`-Register` z `-Path` jest teraz `bad-switches`, więc stary przypadek z `$noWindowConfig` nie sprawdzałby `no-window`). Nazwa i asercje bez zmiany.
- Decyzje planu D1 (5 kluczy, `nights` na liście) bez zmiany. Nie zmieniono: `tools/live-run*`, `tools/drift-probe-summary.mjs`, `tools/drift-probe.config.json`, AD-23.

## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 23 findings — high 0, medium 2, low 14, false 7, maybe-false 0
- findings:
  - Blind Hunter:
    - `[low]` `[reject]` Test `r12-key-list-is-the-list-of-the-plan` porównuje stałą z jej kopią i nie łapie dryfu względem czytników kluczy — plan wprost wymaga tego przypadku (lista (b) w Always), a test z kodem czytników dotykałby plików wpisu 7.11; szkoda tylko dla przyszłego nowego klucza, poprawka to skan cudzych skryptów (złożoność większa niż bezpośrednia poprawka).
    - `[low]` `[reject]` Główny checkout na innej gałęzi niż `master` daje `config-not-committed` — to zamierzone (bieg czyta tylko `master`), komunikat „commit the change to master, or restore the file” mówi, co zrobić; rzadki układ.
    - `[low]` `[reject]` Odmowa pokazuje nazwy kluczy bez wartości — kosmetyka, `git show` pokazuje wartość; poprawka to nowy kod wydruku.
    - `[low]` `[reject]` Zadanie nie śledzi późniejszych commitów zmieniających `windowStart` na `master` — zachowanie sprzed wpisu (wcześniej to samo z plikiem roboczym), kroki użytkownika 5-7 w Notes epiki mówią o ponownej rejestracji; poprawka (porównanie z zarejestrowanym wyzwalaczem) to nowa funkcja poza intencją. Ta sama przyczyna: wiersz Edge „późniejszy commit”.
    - `[medium]` `[patch]` Brak przypadków dla gałęzi „nie obiekt JSON” i „pusty tekst” oraz dla BOM w tekście commitu — poprawka: przypadki `r12-committed-config-not-an-object-is-refused`, `r12-committed-config-empty-is-refused`, `r12-committed-config-with-a-bom-is-read` (PASS w 5.1 i 7; BOM przechodzi przez prawdziwy `git show`, więc obawa o `ï»¿` nie zachodzi).
    - `[low]` `[patch]` Brak przypadków dla kontroli okna i limitu z tekstu commitu — poprawka: `r12-window-of-the-commit-is-checked` (`bad-window` z commitu przy równym pliku roboczym) i `r12-time-limit-comes-from-the-commit` (`PT1H30M` z commitu). Stopień `low`: ścieżka `Get-DriftProbeTaskSettings` jest już pokryta przez `r4-t3`/`r4-t4`, a źródło obiektu pokrywa mutacja.
    - `[low]` `[patch]` Pomoc nie mówi, że nieczytelny albo nie-obiektowy plik roboczy daje `bad-config` — poprawka: zdanie w `.DESCRIPTION`.
    - `[low]` `[reject]` Każda porażka `rev-parse`/`show` daje `no-master`/`no-committed-config` — komunikat nazywa skutek (brak commitu / brak pliku) i odmowa jest bezpieczna; rozróżnianie przyczyn git to dodatkowa gałąź.
    - `[false]` `[reject]` Pomocnik repozytorium nie czyści `GIT_*` i nie sprząta — `Invoke-DriftProbeGit` zdejmuje zmienne `GIT_*`, `Invoke-DriftProbeTaskSelfTest` usuwa `$temp` w `finally`; Git 2.45.1 ma `--initial-branch` (plan, Verification), `autocrlf` nie zmienia wartości JSON.
    - `[false]` `[reject]` Koszt czasowy self-testu — zmierzone: 10 s (5.1) i 11 s (7) dla 128 przypadków, bez wpływu na budżet bramki (`7.12-dev-test-6.log`, `-7.log`).
    - `[low]` `[reject]` Dwa zapisy tej samej ścieżki (`tools\drift-probe.config.json` i stała z ukośnikiem) — kosmetyka, jedno użycie każdego.
  - Edge Case Hunter:
    - `[low]` `[reject]` Klucz nieobecny a jawna wartość domyślna (`allowLocked` false) albo `90` a `90.0` daje różnicę — Always planu mówi, że brak klucza po jednej stronie to różnica (D4), wynik jest bezpieczny (odmowa, fix to commit); rzadkie.
    - `[low]` `[reject]` Plik roboczy jako folder daje „does not exist” — nierealne w użyciu; poprawka to nowa gałąź.
    - `[low]` `[reject]` `-Depth 5` obcina wartości zagnieżdżone głębiej — klucze listy są skalarne, a `-Depth 5` wpisano w Always planu.
    - `[low]` `[reject]` Późniejszy commit okna po rejestracji — ta sama przyczyna co wiersz Blind „zadanie nie śledzi”.
  - Verification Gap Reviewer:
    - `[medium]` `[patch]` Tekst commitu z BOM i końcami CRLF nie jest czytany przez prawdziwy git w żadnym przypadku — poprawka: `r12-committed-config-with-a-bom-is-read` (ta sama przyczyna co wiersz Blind „brak przypadków dla gałęzi”; commit `df7f49ac`).
    - `[false]` `[reject]` Przypadki `r12-ref-...` i `r12-key-list-...` to testy tekstu, nie zachowania — to dokładnie ich zadanie (dryf ref), nie liczą się jako pokrycie zachowania; zachowanie pokrywają przypadki R4-C1..C11.
    - `[false]` `[reject]` Brak przebiegu procesu bez `-ConfigPath` na prawdziwym checkoutcie — komenda 7 z `## Verification` (skrypt z worktree, bez przełączników) przeszła przez prawdziwy `git rev-parse --git-common-dir`, `rev-parse refs/heads/master` i `git show` i dała `REFUSED no-window`, kod 2.
  - Intent Alignment Auditor (opisowy; każda rozbieżność jako wiersz):
    - `[low]` `[reject]` Powierzchnia procesu z prawdziwym checkoutem poza self-testem — ta sama przyczyna i ten sam dowód co wiersz Gap (komenda 7).
    - `[false]` `[reject]` Lista kluczy szersza niż cztery klucze z opisu (`nights`) — opis zostawia listę builderowi, D1 planu zapisuje powód.
    - `[false]` `[reject]` Wybory przy braku pliku roboczego, pliku roboczym nie-JSON i kolejności kontroli — ustalone w Always i D2/D3 planu.
    - `[false]` `[reject]` Przypadki `r4-t6` i `r4-t2` z `-Register` przeniesione z `-Path` na repozytorium git — konieczne, bo `-Register` z `-Path` jest `bad-switches` (Implementation Notes); nazwy i asercje bez zmiany.
    - `[low]` `[reject]` Asercja `TRIGGER ... 02:00` w `r12-commit-equals-working-prints-the-commit-window` zachodzi też dla okna z pliku roboczego — ze źródłem commitu wiąże ją linia `CONFIG refs/heads/master <sha>`, a źródło okna łapie mutacja w `r12-commit-without-window-...`.

## Design Notes

Decyzje (2026-12-23 (auto), plan, maszyna ALDER):
- D1. Lista kluczy (b): 5 kluczy z Always. `nights` jest na liście, bo `summary` go czyta, a wpis 11 dodaje `summary` na końcu biegu `-Trigger probe`; bez wpisu 11 klucz czyta tylko `summary` z CLI. Różnica w `nights` daje odmowę, a koszt to jeden commit więcej. `devicesPath` i `devicesMarkers` są poza listą (verify 1 podaje `devicesPath` jako przykład).
- D2. Nowe powody `REFUSED`: `no-master`, `no-committed-config`, `config-not-committed`. Tekst commitu, który nie jest obiektem JSON, i plik roboczy, który nie jest obiektem JSON, to istniejący powód `bad-config` ze źródłem w szczególe.
- D3. Brak pliku roboczego to różnica, a nie `bad-config`: bieg go nie czyta, ale usunięcie bez commitu to też niezacommitowana zmiana. Klucze w szczególe to te, które ma commit.
- D4. Wartości porównywane po parsowaniu, nie tekst pliku: zmiana odstępów albo kolejności kluczy (np. formatowanie w edytorze) nie blokuje rejestracji.
- D5. Linia `CONFIG refs/heads/master <sha>: tools/drift-probe.config.json` tylko w trybie bez `-ConfigPath` i tylko przed liniami definicji (odmowy nadal mają `REFUSED` w linii 0). Użytkownik widzi SHA, z którego pochodzi godzina.
- D6. Stała ref jest kopią, nie importem `start.ps1` (plik wpisu 11, ładowany z całym skryptem biegu). Dryf łapie przypadek `r12-ref-is-the-ref-of-the-live-run`.
- D7. Kopia logiki odczytu `git show` z `start.ps1` zostaje kopią: wspólny moduł zmieniłby pliki wpisu 11.

Kształt odczytu (przykład, nie kod docelowy):

```powershell
$committed = Get-DriftProbeCommittedConfig -RepoRoot $RepoRoot -Git $Git   # no-master | no-committed-config
$config = ConvertFrom-DriftProbeConfigText -Text $committed.Text -Source "refs/heads/master $($committed.Sha)"
$working = <working file parsed, or $null when the file is missing>          # bad-config when not JSON
$keys = @(Get-DriftProbeConfigDifferences -Committed $config.Config -Working $working)
if ($keys.Count -gt 0) { REFUSED config-not-committed: ($keys -join ', ') (...) ; exit 2 }
$window = Get-DriftProbeTaskSettings -Config $config.Config                 # the window of the commit
```

Mutacja (verify 3): w `Invoke-DriftProbeTaskCommand` tekst commitu zastąpiony tekstem pliku roboczego (`$committed.Text = [System.IO.File]::ReadAllText(<plik roboczy>)`). Wtedy porównanie nie widzi różnicy, a okno pochodzi z pliku roboczego. Oczekiwana czerwień: `CASE FAIL r12-commit-without-window-working-with-window-is-refused: expected exit 2 and REFUSED config-not-committed: windowStart, windowEnd; got exit 0, lines [...]` (szczegół przypadku ma ten kształt), `SELFTEST FAIL`, kod 1.

## Verification

Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; sprawdzone na etapie planu). Git 2.45.1 (ma `--initial-branch`). Każdy przebieg testu startuje dopiero po `WaitOne(0)` na mutexie `Local\MediaStation.Gate` i zwalnia go po końcu:

```powershell
$m = New-Object System.Threading.Mutex($false, 'Local\MediaStation.Gate'); if (-not $m.WaitOne(0)) { 'GATE BUSY' } else { try { <komenda> } finally { $m.ReleaseMutex() } }
```

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: `SELFTEST PASS (<n> cases)`, exit 0; wszystkie przypadki r12 i dotychczasowe r4 PASS (verify 1, 2, 4, 5).
- `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: jak wyżej w PowerShell 7 (verify 5).
- Mutacja (po commicie kodu): edycja z Design Notes, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest`, potem `git checkout -- tools/register-drift-probe-task.ps1` i `git diff --quiet -- tools/register-drift-probe-task.ps1` -- expected: `CASE FAIL r12-commit-without-window-working-with-window-is-refused` z komunikatem asercji, `SELFTEST FAIL`, exit 1; po przywróceniu diff pusty, exit 0 (verify 3). Zapisać pełną linię `CASE FAIL`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1 -List` -- expected: exit 0, lista ma `register-drift-probe-task` (verify 5: krok `selftests` bramki wykrywa skrypt).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1` (z worktree, podgląd, czyta główny checkout tylko do odczytu) -- expected: `REFUSED no-window: ...`, exit 2 (master ma puste okno), albo `REFUSED config-not-committed: ...`, exit 2, gdy główny checkout ma niezacommitowaną zmianę configu; zapisać wynik.
- `$t = Get-ScheduledTask -TaskPath '\' -TaskName 'MediaStation-DriftProbe' -ErrorAction SilentlyContinue; "found=$($null -ne $t)"` i `schtasks /Query /TN MediaStation-DriftProbe; "exit=$LASTEXITCODE"`, na początku i na końcu etapu dev -- expected: brak zadania, `schtasks` exit 1 (verify 6).
- `git diff --name-only 524723341d6881c5ca0b323ed30d43d8a12a8ee0 HEAD` -- expected: tylko `tools/register-drift-probe-task.ps1`, ten plan i ewentualnie `_bmad-output/initiative-mediastation-mvp/deferred-work.md`; brak `tools/live-run*`, `tools/drift-probe-summary.mjs`, `tools/drift-probe.config.json`.
- Nie dotyczy: `dotnet test --filter "Category!=Desktop"` i `npm test` (wpis nie zmienia `src`, `tests` ani `web`; nowe testy Node: brak). Pełna bramka (`tools/run-gates.ps1`, wspólny verify epiki: `GATE PASS`, `MAP ... gap` bez wzrostu) to bramka scalenia Epic Leada, nie etapu dev (verify 7).

**Live (not-applicable: live checks off):**
- Rejestracja zadania przez użytkownika (`-Register` w głównym checkoucie po commicie okna na `master`) i porównanie `Export-ScheduledTask -TaskPath '\' -TaskName MediaStation-DriftProbe` z wydrukiem: krok użytkownika 6 z Notes epiki; `not-applicable`, powód `live checks off`.
- Pierwsza noc zadania z oknem z commitu (`tonight` bez `no-window`): bieg `-Trigger probe`; `not-applicable`, powód `live checks off`.

### Wynik etapu dev (2026-12-23, ALDER, baza `524723341d6881c5ca0b323ed30d43d8a12a8ee0`, kod `a07abe1e3ab32a214b30cd1a5e2036da08beb3c0`)

Maszyna: ALDER (`$env:COMPUTERNAME`). Przed każdym przebiegiem mutex `Local\MediaStation.Gate` był wolny (`WaitOne(0)` prawda) i został zwolniony po przebiegu. Pełna bramka `tools/run-gates.ps1` nie była uruchamiana (reguła etapu; bramka scalenia jest Epic Leada). Logi w `%TEMP%\mediastation-briefs\`.

| # | Komenda | Commit | Kod | Wynik / log |
|---|---------|--------|-----|-------------|
| 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | drzewo, które stało się `a07abe1e` | 0 | `SELFTEST PASS (123 cases)`, 19 przypadków `r12-*` PASS; `7.12-dev-test-1.log` |
| 2 | `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | to samo drzewo | 0 | `SELFTEST PASS (123 cases)`; `7.12-dev-test-2.log` |
| 3 | mutacja: w `Invoke-DriftProbeTaskCommand` tekst commitu zastąpiony tekstem pliku roboczego, potem `powershell ... -SelfTest` | `a07abe1e` + edycja | 1 | czerwień, `SELFTEST FAIL (9 of 44 cases)`; `7.12-dev-test-3-mutation.log`. Pełna linia: `CASE FAIL r12-commit-without-window-working-with-window-is-refused`, szczegół: `expected exit 2 and REFUSED config-not-committed: windowStart, windowEnd (...; got print exit 0, lines [CONFIG refs/heads/master f7b1828f1094c3f52c23e12e00c45580ef3fe3d0: tools/drift-probe.config.json \| TASK MediaStation-DriftProbe: ... \| TRIGGER daily at=01:00 ...`. Poza nim czerwone: `r12-difference-in-<5 kluczy>-is-refused`, `r12-committed-config-not-json-is-refused`, `r12-working-config-not-json-is-refused`, `selftest-did-not-crash` (przypadek r12-missing-working-file czyta brakujący plik). Po `git checkout -- tools/register-drift-probe-task.ps1`: `git diff --quiet` kod 0. |
| 4 | jak 1, na commicie | `a07abe1e` | 0 | `SELFTEST PASS (123 cases)`; `7.12-dev-test-4.log` |
| 5 | jak 2, na commicie | `a07abe1e` | 0 | `SELFTEST PASS (123 cases)`; `7.12-dev-test-5.log` |
| 6 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1 -List` (krok `selftests`) | `a07abe1e` | 0 | lista ma `register-drift-probe-task` |
| 7 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1` (z worktree, podgląd, główny checkout tylko do odczytu) | `a07abe1e` | 2 | `REFUSED no-window: windowStart or windowEnd is not set (the window comes from the measurement)` (master ma puste okno) |
| 8 | `Get-ScheduledTask -TaskPath '\' -TaskName 'MediaStation-DriftProbe'` i `schtasks /Query /TN MediaStation-DriftProbe`, na początku i na końcu etapu | `a07abe1e` | schtasks 1 | oba razy `found=False`, `schtasks` kod 1 (zadanie nie zarejestrowane) |
| 9 | `git diff --name-only 524723341d6881c5ca0b323ed30d43d8a12a8ee0 HEAD` | po commicie kodu | 0 | tylko `tools/register-drift-probe-task.ps1` i ten plan; brak `tools/live-run*`, `tools/drift-probe-summary.mjs`, `tools/drift-probe.config.json` |

Po przeglądzie (poprawki `patch`, commit `df7f49ac7ba878e2c5ff9443539fdc3ebfcdce35`, 5 nowych przypadków `r12-*`, zdanie w pomocy), komendy z wierszy 1 i 2 uruchomione ponownie na tym commicie:

| # | Komenda | Commit | Kod | Wynik / log |
|---|---------|--------|-----|-------------|
| 10 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | `df7f49ac` | 0 | `SELFTEST PASS (128 cases)`, 24 przypadki `r12-*` PASS, 10 s; `7.12-dev-test-6.log` |
| 11 | `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` | `df7f49ac` | 0 | `SELFTEST PASS (128 cases)`, 11 s; `7.12-dev-test-7.log` |
| 12 | `Get-ScheduledTask`/`schtasks /Query` na końcu etapu | `df7f49ac` | schtasks 1 | `found=False`, zadanie nie zarejestrowane |

Czerwone testy: brak poza celową mutacją (wiersz 3). Nie dotyczy: `dotnet test --filter "Category!=Desktop"` i `npm test` (wpis nie zmienia `src`, `tests` ani `web`); pełna bramka (`GATE PASS`, `MAP ... gap` bez wzrostu) to bramka scalenia Epic Leada.

Matryca I/O: R4-C1 `r12-commit-without-window-working-with-window-is-refused`; R4-C2 `r12-commit-equals-working-prints-the-commit-window`; R4-C3 `r12-difference-outside-the-list-is-not-refused-devicesPath` i `-devicesMarkers`; R4-C4 `r12-difference-in-<klucz>-is-refused` (5); R4-C5 `r12-no-master-is-refused`; R4-C6 `r12-no-committed-config-is-refused`; R4-C7 `r12-committed-config-not-json-is-refused`; R4-C8 `r12-working-config-not-json-is-refused`; R4-C9 `r12-missing-working-file-is-refused`; R4-C10 `r12-register-reads-the-commit`; R4-C11 `r12-register-with-config-path-is-refused`; R4-C12 przypadki `r4-t1`..`r4-t5`, `r4-t8` bez zmiany nazw i PASS. Wszystkie biegły i przeszły (wiersze 1, 2, 4, 5).

Kryterium pomocy (`Get-Help`): `.DESCRIPTION` mówi, że okno pochodzi z commitu `refs/heads/master` głównego checkoutu, a lista powodów `REFUSED` ma `config-not-committed`, `no-master`, `no-committed-config`.

**Live (not-applicable: live checks off):**
- Rejestracja zadania przez użytkownika (`-Register` w głównym checkoucie po commicie okna na `master`) i porównanie `Export-ScheduledTask -TaskPath '\' -TaskName MediaStation-DriftProbe` z wydrukiem: `not-applicable`, powód `live checks off`.
- Pierwsza noc zadania z oknem z commitu (`tonight` bez `no-window`): bieg `-Trigger probe`; `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev (bmad-build-auto `7.12 full`), maszyna ALDER, baza `524723341d6881c5ca0b323ed30d43d8a12a8ee0`, kod w commitach `a07abe1e3ab32a214b30cd1a5e2036da08beb3c0` (zmiana) i `df7f49ac7ba878e2c5ff9443539fdc3ebfcdce35` (poprawki po przeglądzie).

- Zmiana: skrypt rejestracji bez `-ConfigPath` bierze okno, limit i `allowLocked`/`nights` z `git show <sha>:tools/drift-probe.config.json`, gdzie `<sha>` to `refs/heads/master` głównego checkoutu, i odmawia (`REFUSED config-not-committed: <klucze>`, kod 2) przy różnicy pliku roboczego w kluczach listy (b); nowe powody `no-master`, `no-committed-config`; linia `CONFIG`; `-Register` z `-Path` w poleceniu to `bad-switches`.
- Pliki: `tools/register-drift-probe-task.ps1` (kod, pomoc, self-test); ten plan.
- Przegląd (thorough, 4 soczewki, 23 znaleziska: high 0, medium 2, low 14, false 7): poprawki `patch` 3 wpisy z 4 znalezisk (medium 1 wpis z 2 znalezisk, low 2); odroczone 0; odrzucone 19 z powodami w `## Review Triage Log`.
- Follow-up review recommendation: `false` (poprawiony 1 wpis `medium`, żaden `high`; poprawki to przypadki testowe i zdanie w pomocy, brak niezweryfikowanego ryzyka).
- Weryfikacja: self-test w Windows PowerShell 5.1 i pwsh 7 na `df7f49ac`: `SELFTEST PASS (128 cases)`, kod 0, po 10-11 s; mutacja źródła okna: `CASE FAIL r12-commit-without-window-working-with-window-is-refused`, `SELFTEST FAIL`, kod 1, po przywróceniu diff pusty; `run-all-check-selftests.ps1 -List` ma skrypt; podgląd z worktree: `REFUSED no-window`, kod 2; zadanie `MediaStation-DriftProbe` nie zarejestrowane (`found=False`, `schtasks` 1). Pełna bramka nie uruchamiana (bramka scalenia: Epic Lead). Komendy, kody i logi: `## Verification`.
- Ryzyka resztkowe: zadanie nie śledzi późniejszej zmiany okna na `master` po rejestracji (jak przed wpisem; ponowna rejestracja, kroki użytkownika 5-7 epiki); lista kluczy (b) nie ma testu względem czytników (komentarz i plan). Live (`-Register` użytkownika, pierwsza noc): `not-applicable`, powód `live checks off`.
