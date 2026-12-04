---
title: '`release.yml`: tag spoza `master` i `release/*` zatrzymuje workflow, a wydanie stabilne jest jawnie „latest”'
type: feature
ticket: '33'
created: '2026-12-05'
status: ready-for-dev
baseline_revision: 'c33c34ec061d48266ed0c987c041b283e54a0c22'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/backlog/story-release-yml-tag-spoza-master-i-release-zatrzymuje-workflow.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `release.yml` buduje i publikuje każdy tag `v*`, na jakiejkolwiek gałęzi leży jego commit. `gh release create` nie ustawia „latest” jawnie, a GitHub wybiera „latest” po dacie commita, więc łatka starej linii albo tag na starszym commicie może przejąć lub stracić „latest” (analiza strategii wydań, §1.2, §5; reguły P3 i P6 przyjęte przez użytkownika 2026-12-05).

**Approach:** Checkout z pełną historią (`fetch-depth: 0`). Nowy krok zaraz po odczycie wersji sprawdza `git merge-base --is-ancestor` commitu tagu względem `origin/master` i każdej `origin/release/*`; gdy żadna nie zawiera commitu, krok kończy się `exit 1`. Krok publikacji dodaje `--latest` dla wersji bez sufiksu; wersja z sufiksem dostaje tylko `--prerelease`. Testy `ReleaseWorkflowTests` dostają dwie nowe reguły tekstu (`Origin`, `Latest`), rozszerzoną regułę `Order` i test, który uruchamia skrypt nowego kroku w repo git w `%TEMP%`.

## Boundaries & Constraints

**Always:**
- Nowy krok stoi zaraz po kroku `id: version`, przed `Set up .NET` (a więc przed bramką): obcy tag nie zużywa czasu runnera.
- Krok czyta tylko zmienne domyślne runnera (`$env:GITHUB_REF`), bez `${{ }}` w skrypcie i bez `env:`; klucze kroku to tylko `name` i `run` (jak bramka: bez `if`, bez `continue-on-error`).
- Każdy błąd daje `exit 1` z komunikatem po angielsku: brak `origin/master` w checkoucie, wynik `git merge-base` inny niż 0 i 1, commit poza wszystkimi gałęziami.
- Linia przełącznika publikacji zostaje taka, jak dziś, z dodaną gałęzią `else`: `if ($env:VERSION.Contains('-')) { $flags += '--prerelease' } else { $flags += '--latest' }`. Istniejący regex w `The_publish_step_has_both_assets_and_a_prerelease_switch` dalej ją znajduje.
- Testy czerwone najpierw: nowe testy padają na starym `release.yml` asercją z komunikatem, nie błędem kompilacji.
- Live checks off: bez uruchamiania aplikacji i Edge, bez `tools/check-*` (poza `-SelfTest`), `dotnet test` tylko z `--filter "Category!=Desktop"`.

**Never:**
- Nie zmieniać: wyzwalacza (`push` tagów `v*`), `permissions`, listy akcji i ich wersji (`actions/checkout@v7` zostaje; `CiWorkflowTests` porównuje wersje z `ci.yml`), kroków bramki, pakietu i jego sprawdzenia, aktywów, `--verify-tag`, `--title`, `--generate-notes`.
- Bez `--latest=false` dla wersji z sufiksem (decyzja w Notes biletu) i bez API `make_latest`.
- Bez zmian w `ci.yml`, `src/`, Updaterze, architekturze (AD-13, AD-20), `tools/check-release-package.ps1` (nie czyta flag publikacji: `grep` daje tylko opis `-Version`), `.nimbalyst/trackers/*`. Bez gałęzi `release/*`, skryptu `release-manifest` i revertów.
- Bez `git fetch` w nowym kroku: pełną historię i gałęzie `origin/*` daje `fetch-depth: 0` checkoutu.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwany wynik | Błąd |
|---|---|---|---|
| Tag na `master` | commit tagu osiągalny z `origin/master` | krok wypisuje gałąź, exit 0; reszta kroków jak dziś | brak |
| Tag na `release/1.2` | commit tylko na `origin/release/1.2` | exit 0 | brak |
| Tag adnotowany | `git tag -a` na commicie z `origin/master` | exit 0 (`merge-base` sam dochodzi do commitu) | brak |
| Tag z obcej gałęzi | commit tylko na `origin/feature` albo bez gałęzi | exit 1, bramka, pakiet i publikacja nie biegną | komunikat: tag nie leży na `origin/master` ani na `origin/release/*`; wypchnij gałąź, potem tag |
| Gałąź `releasefoo` | commit tylko na `origin/releasefoo` | exit 1 | jak wyżej |
| Płytki checkout | brak `refs/remotes/origin/master` | exit 1 | komunikat: brak `origin/master`, krok wymaga pełnej historii (`fetch-depth: 0`) |
| Błąd `git` | `merge-base` zwraca kod inny niż 0 i 1 | exit 1 | komunikat z kodem wyjścia |
| Wydanie stabilne | `VERSION` = `1.2.3` | `gh release create … --latest` | brak |
| Wydanie z sufiksem | `VERSION` = `1.2.3-rc.1` | `gh release create … --prerelease`, bez `--latest` | brak |

</intent-contract>

## Code Map

- `.github/workflows/release.yml` -- 80 linii. Checkout (linie 22–23) dostaje `with:` / `fetch-depth: 0`. Nowy krok wstawić między krokiem `Read the version from the tag` (linie 26–35) a `Set up .NET` (linia 37). Publikacja: linia 78 (`if ($env:VERSION.Contains('-')) { $flags += '--prerelease' }`) dostaje `else { $flags += '--latest' }`. Komentarz nagłówka (linie 1–4) dostaje jedno zdanie o gałęzi tagu i „latest” (backlog-33). Domyślna powłoka to `pwsh`; GitHub dokleja przed skryptem `$ErrorActionPreference = 'stop'`, a po nim `if ((Test-Path -LiteralPath variable:\LASTEXITCODE)) { exit $LASTEXITCODE }`.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- `Rules` (linia 33: `Gate`, `Order`), `The_rule_set_is_the_one_that_the_matrix_uses` (linia 112), `A_strange_file_gives_problems_and_no_exception` (linia 124, obejmuje każdą regułę z `Rules`), teoria wierszy zepsutych kopii (linie 135–162) z `Break` (linia 170) i `Expect` (linia 193), `GateProblems` (linia 210, wzór sprawdzenia kluczy kroku: `AllowedGateStepKeys`), `OrderProblems` (linia 269), `GateStep` (linia 23, wzór kotwicy tekstu kroku), pomocnicze `StepsOf`, `Child`, `ScalarOf`, `RunOf`, `Replace` (asercja kotwicy), `WorkflowText` (CRLF → LF), `Steps`, `Run`, `FindRepoRoot`.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs:24-44` -- wzór uruchomienia `pwsh` przez `ProcessStartInfo("pwsh")` z czytelnym błędem, gdy `pwsh` nie startuje.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- czyta z `release.yml` tylko wersje akcji (`ActionProblems`, `ReleaseActionVersion`); `with:` w checkoucie `release.yml` go nie dotyczy (zakaz `with` dotyczy tylko `ci.yml`). Bez zmian.
- `docs/release.md` -- „How to make a release” (linie 7–17), „What the workflow does” (linie 19–32: lista 6 kroków i zdanie „step 6 fails”). Język: angielski.
- Tylko do odczytu: `tools/check-release-package.ps1` (nie czyta flag `gh`), `tools/run-gates.ps1` (bramka; linia 155: krok `dotnet-test` z filtrem `Category!=Desktop`), `tools/coverage-map.json` (mapuje skrypty, nie testy xUnit; bez zmian).
- Zachowanie `git` sprawdzone na ALDER (git 2.45.1) w repo w `%TEMP%`: `git for-each-ref --format='%(refname)' refs/remotes/origin/master refs/remotes/origin/release/` daje `origin/master` i każdą `origin/release/<x>` (także `release/x/y`), bez `origin/releasefoo`; `git merge-base --is-ancestor <tag adnotowany> <gałąź>` daje 0; commit spoza gałęzi daje 1; nieznana gałąź daje 128. `gh` 2.88.1: `--latest` ustawia „Latest”, `--latest=false` wyłącza.

## Tasks & Acceptance

**Execution:**
- [ ] Krok czerwony -- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- najpierw same testy z dwóch punktów niżej, przy starym `release.yml`. Uruchomić `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"`, pełny wynik do `%TEMP%\mediastation-briefs\backlog-33-dev-red.log`. Zapisać w Implementation Notes nazwy czerwonych testów i komunikaty asercji; żaden błąd kompilacji -- kryterium 6 biletu.
- [ ] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguły tekstu:
  - `Rules` dostaje `["Origin"] = (workflow, _) => OriginProblems(workflow)` i `["Latest"] = (workflow, _) => LatestProblems(workflow)`; `The_rule_set_is_the_one_that_the_matrix_uses` oczekuje `["Gate", "Latest", "Order", "Origin"]`.
  - `OriginProblems`: dokładnie jeden krok z `git merge-base --is-ancestor` (inaczej problem z tekstem `merge-base --is-ancestor`); jego `run` ma `refs/remotes/origin/master` i `refs/remotes/origin/release/` (problem z tymi tekstami); ma linię, która po `Trim()` to `exit 1` (problem z tekstem `exit 1`); klucze kroku tylko `name` i `run` (problem z nazwą klucza, np. `continue-on-error`); checkout (`actions/checkout@…`) ma `with` → `fetch-depth` równe `0` (problem z tekstem `fetch-depth: 0`).
  - `OrderProblems`: krok `merge-base --is-ancestor` jest na liście wymaganych kroków; warunek `version < origin && origin < dotnet`, inaczej problem `the tag branch check must come right after the version, before setup .NET`. Test faktu zmienia nazwę na `The_steps_run_in_the_order_version_tag_branch_gate_package_check_publish`.
  - `LatestProblems`: dokładnie jeden krok z `gh release`; jego `run` ma linię (po `Trim()`) `if ($env:VERSION.Contains('-')) { $flags += '--prerelease' } else { $flags += '--latest' }`; tekst `--latest` występuje w `run` dokładnie raz; brak tekstu `--latest=`. Każdy problem zawiera `--latest`.
  - Nowe fakty: `The_tag_must_be_on_master_or_a_release_branch` → `AssertClean("Origin")`, `A_stable_release_is_latest_and_a_prerelease_is_not` → `AssertClean("Latest")`.
  - Nowe wiersze zepsutych kopii (`Break` i `Expect`, stała `OriginStep` z dokładnym tekstem nowego kroku jak `GateStep`): `no-origin-step` (Origin: `merge-base --is-ancestor`), `origin-after-gate` (krok przeniesiony przed `Package`; Order: `tag branch check must come`), `origin-no-exit-1` (każde `exit 1` w kroku na `exit 0`; Origin: `exit 1`), `origin-master-only` (bez `refs/remotes/origin/release/`; Origin: `refs/remotes/origin/release/`), `origin-continue-on-error` (Origin: `continue-on-error`), `checkout-shallow` (bez `with:`/`fetch-depth: 0`; Origin: `fetch-depth: 0`), `checkout-depth-1` (`fetch-depth: 1`; Origin: `fetch-depth: 0`), `stable-no-latest` (bez `else { … '--latest' }`; Latest: `--latest`), `latest-on-suffix` (`'--latest'` dodane do listy `$flags = @(…)`; Latest: `--latest`), `latest-false` (`'--latest'` → `'--latest=false'`; Latest: `--latest`).
- [ ] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- symulator kroku: teoria `The_tag_branch_check_passes_a_tag_on_master_or_a_release_branch_and_stops_any_other` z wierszami macierzy I/O („Tag na `master`”, „Tag na `release/1.2`”, „Tag adnotowany”, „Tag z obcej gałęzi”, „Gałąź `releasefoo`”, „Płytki checkout”). Test bierze `run` kroku `merge-base --is-ancestor` z prawdziwego `release.yml` (brak kroku = asercja z komunikatem), zapisuje go do pliku `.ps1` w katalogu tymczasowym z prefiksem i sufiksem jak GitHub (`$ErrorActionPreference = 'stop'` … `if ((Test-Path -LiteralPath variable:\LASTEXITCODE)) { exit $LASTEXITCODE }`), buduje repo `git` w `%TEMP%` (`git -c user.name=… -c user.email=… -c commit.gpgsign=false -c tag.gpgsign=false`; gałęzie zdalne przez `git update-ref refs/remotes/origin/<x> <sha>`), uruchamia `pwsh -NoProfile -NonInteractive -File <plik>` z `WorkingDirectory` = repo i `GITHUB_REF=refs/tags/v…` w środowisku procesu. Oczekuje kodu wyjścia 0 albo różnego od 0 i, przy błędzie, tekstu w stderr/stdout (`origin/master`). Katalog usuwa w `finally`. Bez `[Trait("Category", "Desktop")]`: bez okien i pierwszego planu.
- [ ] `.github/workflows/release.yml` -- `fetch-depth: 0` w checkoucie; nowy krok (Design Notes); `else { $flags += '--latest' }` w publikacji; zdanie w nagłówku -- kryteria 1–5 biletu.
- [ ] `docs/release.md` -- „How to make a release”: punkt 1 mówi, że commit musi leżeć na `master` albo na gałęzi `release/*` i że gałąź trzeba wypchnąć przed tagiem; zdanie, że tag na innym commicie zatrzymuje workflow w drugim kroku. „What the workflow does”: nowy punkt 2 (sprawdzenie gałęzi tagu, `git merge-base --is-ancestor`, pełna historia), numeracja dalej o jeden, „step 6 fails” → „step 7 fails”; zdanie, że wydanie stabilne (bez sufiksu) jest „Latest” (`--latest`), a z sufiksem prerelease i nigdy „Latest” -- kryterium 7 biletu.

**Acceptance Criteria:**
- Given stary `release.yml` i nowe testy, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"`, then nowe testy są czerwone przez asercję z komunikatem, a projekt się kompiluje.
- Given nowy `release.yml`, when biegnie ten sam filtr, then każdy test `ReleaseWorkflowTests` jest zielony: prawdziwy plik daje zero problemów w regułach `Gate`, `Order`, `Origin`, `Latest`, a każdy wiersz zepsutej kopii daje oczekiwany problem.
- Given nowy `release.yml`, when symulator uruchamia skrypt kroku w repo z `%TEMP%`, then tag na `origin/master`, na `origin/release/1.2` i tag adnotowany dają exit 0, a tag z obcej gałęzi, z `origin/releasefoo` i checkout bez `origin/master` dają exit różny od 0 z komunikatem po angielsku.
- Given gałąź biletu, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-33`, then ostatnia linia wyniku to `GATE PASS`.
- Given `docs/release.md`, when czytelnik czyta „How to make a release” i „What the workflow does”, then znajduje warunek gałęzi tagu, wypchnięcie gałęzi przed tagiem, krok sprawdzenia na liście i regułę „Latest” dla wydania stabilnego.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (2026-12-05 (auto)):
- Sprawdzenie bez `git fetch`: `actions/checkout` z `fetch-depth: 0` pobiera wszystkie gałęzie do `refs/remotes/origin/*` i wszystkie tagi. Jedno źródło danych, krótszy krok.
- Commit tagu to `$env:GITHUB_REF` (`refs/tags/v…`), nie `GITHUB_SHA`: `merge-base` dochodzi do commitu także przez tag adnotowany (sprawdzone na ALDER), a test symulatora ustawia jedną zmienną.
- Gałęzie wydań przez prefiks `refs/remotes/origin/release/` w `git for-each-ref`, nie glob `release/*`: prefiks obejmuje też `release/x/y`, a nie obejmuje `releasefoo`.
- Brak `origin/master` w checkoucie to błąd, nie „brak gałęzi”: płytki klon nie może przejść ani paść cicho (kryterium 2 biletu).
- Symulator w `ReleaseWorkflowTests` ponad kryteria biletu: reguły tekstu nie dowodzą, że skrypt działa, a bieg workflow nie jest możliwy (live checks off). Wzór startu `pwsh` jest już w `RunGatesSelfTestTests`.
- AD-13 nie wymienia kroków workflow, więc nie wymaga zmiany (Notes biletu); plan nie edytuje architektury. `tools/check-release-package.ps1` nie czyta flag `gh`, więc zostaje bez zmian (granica biletu).

Wzór kroku (skrypt; tekst komunikatów po angielsku, nazwa dowolna, np. `Check that the tag is on master or a release branch`):

```powershell
$branches = @(git for-each-ref --format='%(refname)' refs/remotes/origin/master refs/remotes/origin/release/)
if ($LASTEXITCODE -ne 0) { Write-Error "git for-each-ref failed with exit code $LASTEXITCODE."; exit 1 }
if ($branches -notcontains 'refs/remotes/origin/master') { Write-Error 'The checkout has no origin/master: this check needs the full history (fetch-depth: 0).'; exit 1 }
foreach ($branch in $branches) {
  git merge-base --is-ancestor $env:GITHUB_REF $branch
  if ($LASTEXITCODE -eq 0) { Write-Host "The tag $env:GITHUB_REF is on $branch."; exit 0 }
  if ($LASTEXITCODE -ne 1) { Write-Error "git merge-base failed with exit code $LASTEXITCODE for $branch."; exit 1 }
}
Write-Error "The tag $env:GITHUB_REF is not on origin/master or an origin/release/* branch. Push the branch first, then the tag."
exit 1
```

## Verification

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`). Etap planu nie uruchamiał testów; dev zapisuje każdy bieg z komendą, kodem wyjścia, commitem i ścieżką logu w `%TEMP%\mediastation-briefs\backlog-33-dev-*.log`.

**Commands:**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"` na starym `release.yml` -- expected: exit różny od 0, czerwone tylko nowe testy, każdy przez asercję; nazwy i komunikaty w Implementation Notes. (Gdy runner nie przyjmuje `--project`, ścieżka projektu jako argument.)
- Ten sam filtr po zmianie `release.yml` -- expected: exit 0, zero czerwonych.
- `dotnet build -c Release` -- expected: exit 0, 0 błędów.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-33` -- expected: `GATE PASS` (bramka uruchamia `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, testy web, self-testy i mapę pokrycia; to jest jeden pełny bieg testów).
- `actionlint` -- nie ma go na ALDER (`which actionlint`: brak); dev zapisuje to w planie, chyba że go znajdzie.

**Live (not-applicable: live checks off):**
- Bieg `release` z tagiem z obcej gałęzi zatrzymuje się na nowym kroku; tag z `master` i z `release/*` przechodzi; wydanie stabilne ma znacznik „Latest”, a prerelease go nie ma -- `not-applicable`, powód `live checks off` (bez sieci; użytkownik sprawdza przy następnym wydaniu, `ci.yml` po pushu użytkownika sprawdza bramkę).

## Auto Run Result

Status: ready-for-dev (HALT po planowaniu, zgodnie z poleceniem `backlog-33 full. Halt after planning.`). Etap planu na ALDER, baza `c33c34ec061d48266ed0c987c041b283e54a0c22`. Bez zmian w kodzie, bez biegów testów. Render skilla przez `tools/render-skill-retry.py` po `[WinError 5]` przy pierwszym renderze (znany problem z AGENTS.md).
