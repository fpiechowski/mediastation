---
title: '`release.yml`: tag spoza `master` i `release/*` zatrzymuje workflow, a wydanie stabilne jest jawnie „latest”'
type: feature
ticket: '33'
created: '2026-12-05'
status: built
baseline_revision: 'c33c34ec061d48266ed0c987c041b283e54a0c22'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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
- [x] Krok czerwony -- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- najpierw same testy z dwóch punktów niżej, przy starym `release.yml`. Uruchomić `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"`, pełny wynik do `%TEMP%\mediastation-briefs\backlog-33-dev-red.log`. Zapisać w Implementation Notes nazwy czerwonych testów i komunikaty asercji; żaden błąd kompilacji -- kryterium 6 biletu.
- [x] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguły tekstu:
  - `Rules` dostaje `["Origin"] = (workflow, _) => OriginProblems(workflow)` i `["Latest"] = (workflow, _) => LatestProblems(workflow)`; `The_rule_set_is_the_one_that_the_matrix_uses` oczekuje `["Gate", "Latest", "Order", "Origin"]`.
  - `OriginProblems`: dokładnie jeden krok z `git merge-base --is-ancestor` (inaczej problem z tekstem `merge-base --is-ancestor`); jego `run` ma `refs/remotes/origin/master` i `refs/remotes/origin/release/` (problem z tymi tekstami); ma linię, która po `Trim()` to `exit 1` (problem z tekstem `exit 1`); klucze kroku tylko `name` i `run` (problem z nazwą klucza, np. `continue-on-error`); checkout (`actions/checkout@…`) ma `with` → `fetch-depth` równe `0` (problem z tekstem `fetch-depth: 0`).
  - `OrderProblems`: krok `merge-base --is-ancestor` jest na liście wymaganych kroków; warunek `version < origin && origin < dotnet`, inaczej problem `the tag branch check must come right after the version, before setup .NET`. Test faktu zmienia nazwę na `The_steps_run_in_the_order_version_tag_branch_gate_package_check_publish`.
  - `LatestProblems`: dokładnie jeden krok z `gh release`; jego `run` ma linię (po `Trim()`) `if ($env:VERSION.Contains('-')) { $flags += '--prerelease' } else { $flags += '--latest' }`; tekst `--latest` występuje w `run` dokładnie raz; brak tekstu `--latest=`. Każdy problem zawiera `--latest`.
  - Nowe fakty: `The_tag_must_be_on_master_or_a_release_branch` → `AssertClean("Origin")`, `A_stable_release_is_latest_and_a_prerelease_is_not` → `AssertClean("Latest")`.
  - Nowe wiersze zepsutych kopii (`Break` i `Expect`, stała `OriginStep` z dokładnym tekstem nowego kroku jak `GateStep`): `no-origin-step` (Origin: `merge-base --is-ancestor`), `origin-after-gate` (krok przeniesiony przed `Package`; Order: `tag branch check must come`), `origin-no-exit-1` (każde `exit 1` w kroku na `exit 0`; Origin: `exit 1`), `origin-master-only` (bez `refs/remotes/origin/release/`; Origin: `refs/remotes/origin/release/`), `origin-continue-on-error` (Origin: `continue-on-error`), `checkout-shallow` (bez `with:`/`fetch-depth: 0`; Origin: `fetch-depth: 0`), `checkout-depth-1` (`fetch-depth: 1`; Origin: `fetch-depth: 0`), `stable-no-latest` (bez `else { … '--latest' }`; Latest: `--latest`), `latest-on-suffix` (`'--latest'` dodane do listy `$flags = @(…)`; Latest: `--latest`), `latest-false` (`'--latest'` → `'--latest=false'`; Latest: `--latest`).
- [x] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- symulator kroku: teoria `The_tag_branch_check_passes_a_tag_on_master_or_a_release_branch_and_stops_any_other` z wierszami macierzy I/O („Tag na `master`”, „Tag na `release/1.2`”, „Tag adnotowany”, „Tag z obcej gałęzi”, „Gałąź `releasefoo`”, „Płytki checkout”). Test bierze `run` kroku `merge-base --is-ancestor` z prawdziwego `release.yml` (brak kroku = asercja z komunikatem), zapisuje go do pliku `.ps1` w katalogu tymczasowym z prefiksem i sufiksem jak GitHub (`$ErrorActionPreference = 'stop'` … `if ((Test-Path -LiteralPath variable:\LASTEXITCODE)) { exit $LASTEXITCODE }`), buduje repo `git` w `%TEMP%` (`git -c user.name=… -c user.email=… -c commit.gpgsign=false -c tag.gpgsign=false`; gałęzie zdalne przez `git update-ref refs/remotes/origin/<x> <sha>`), uruchamia `pwsh -NoProfile -NonInteractive -File <plik>` z `WorkingDirectory` = repo i `GITHUB_REF=refs/tags/v…` w środowisku procesu. Oczekuje kodu wyjścia 0 albo różnego od 0 i, przy błędzie, tekstu w stderr/stdout (`origin/master`). Katalog usuwa w `finally`. Bez `[Trait("Category", "Desktop")]`: bez okien i pierwszego planu.
- [x] `.github/workflows/release.yml` -- `fetch-depth: 0` w checkoucie; nowy krok (Design Notes); `else { $flags += '--latest' }` w publikacji; zdanie w nagłówku -- kryteria 1–5 biletu.
- [x] `docs/release.md` -- „How to make a release”: punkt 1 mówi, że commit musi leżeć na `master` albo na gałęzi `release/*` i że gałąź trzeba wypchnąć przed tagiem; zdanie, że tag na innym commicie zatrzymuje workflow w drugim kroku. „What the workflow does”: nowy punkt 2 (sprawdzenie gałęzi tagu, `git merge-base --is-ancestor`, pełna historia), numeracja dalej o jeden, „step 6 fails” → „step 7 fails”; zdanie, że wydanie stabilne (bez sufiksu) jest „Latest” (`--latest`), a z sufiksem prerelease i nigdy „Latest” -- kryterium 7 biletu.

**Acceptance Criteria:**
- Given stary `release.yml` i nowe testy, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"`, then nowe testy są czerwone przez asercję z komunikatem, a projekt się kompiluje.
- Given nowy `release.yml`, when biegnie ten sam filtr, then każdy test `ReleaseWorkflowTests` jest zielony: prawdziwy plik daje zero problemów w regułach `Gate`, `Order`, `Origin`, `Latest`, a każdy wiersz zepsutej kopii daje oczekiwany problem.
- Given nowy `release.yml`, when symulator uruchamia skrypt kroku w repo z `%TEMP%`, then tag na `origin/master`, na `origin/release/1.2` i tag adnotowany dają exit 0, a tag z obcej gałęzi, z `origin/releasefoo` i checkout bez `origin/master` dają exit różny od 0 z komunikatem po angielsku.
- Given gałąź biletu, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-33`, then ostatnia linia wyniku to `GATE PASS`.
- Given `docs/release.md`, when czytelnik czyta „How to make a release” i „What the workflow does”, then znajduje warunek gałęzi tagu, wypchnięcie gałęzi przed tagiem, krok sprawdzenia na liście i regułę „Latest” dla wydania stabilnego.

## Implementation Notes

Dev na ALDER, 2026-12-05, baza `c33c34ec061d48266ed0c987c041b283e54a0c22`.

- Pliki: `.github/workflows/release.yml` (checkout `fetch-depth: 0`, nowy krok `Check that the tag is on master or a release branch` zaraz po `version`, `else { $flags += '--latest' }`, zdanie w nagłówku), `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`, `docs/release.md`. Skrypt kroku jest dosłownie wzorem z Design Notes.
- Czerwony bieg (krok czerwony, log `%TEMP%\mediastation-briefs\backlog-33-dev-red.log`, exit 2, 50 testów, 23 czerwone, 0 błędów kompilacji) na starym `release.yml`:
  - nowe testy: `The_tag_must_be_on_master_or_a_release_branch` (`rule Origin: exactly one step must run git merge-base --is-ancestor …, found 0 | the checkout needs with: fetch-depth: 0 …`), `A_stable_release_is_latest_and_a_prerelease_is_not` (`rule Latest: the publish step needs the line … | --latest must stand once … found 0`), `The_steps_run_in_the_order_version_tag_branch_gate_package_check_publish` (`rule Order: the steps must hold checkout, the version, the tag branch check, …`), 8 wierszy simulatora (`release.yml must hold exactly one step with git merge-base --is-ancestor … found 0`), 10 nowych wierszy zepsutych kopii (komunikat `the anchor '…' is not in the text`: kotwica nowego kroku, `with: fetch-depth: 0` i `--latest` nie istnieje w starym pliku).
  - odchylenie od planu: trzy istniejące wiersze (`gate-after-package`, `gate-before-node`, `publish-not-last`) też były czerwone, bo reguła `Order` wymaga teraz kroku sprawdzenia gałęzi (komunikat `rule Order did not report '…'; it reported: [the steps must hold … the tag branch check …]`). To skutek rozszerzenia reguły `Order` z planu, nie błąd; po zmianie `release.yml` są zielone.
- Zielony bieg tego samego filtra po zmianie `release.yml`: exit 0, 50/50 (`backlog-33-dev-green.log`).
- Decyzja (auto, 2026-12-05): symulator uruchamia skrypt przez `pwsh -NoProfile -NonInteractive -Command ". '<plik>'"`, jak runner GitHub (`pwsh -command ". '{0}'"`), nie przez `-File` z planu (wynik lektury review, blind-hunter). Zachowanie to samo, wierniejsze runnerowi.
- Decyzja (auto, 2026-12-05): po review dodane do testów: wiersze symulatora `master-old` (tag na starszym commicie `master`: dowód, że to test przodka, nie czubka) i `unknown-tag` (`merge-base` zwraca 128, komunikat `git merge-base failed with exit code 128`) oraz test `The_publish_step_passes_the_flags_for_the_version_to_gh` (prawdziwy krok publikacji z atrapą `gh.cmd` przed prawdziwym `gh` na `PATH`; sprawdza, że `--latest` i `--prerelease` dochodzą do `gh` jako osobne argumenty).
- `actionlint`: brak na ALDER (`which actionlint`: brak).

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 20 findings — high 0, medium 2, low 14, false 4, maybe-false 0 (patch: 6 wierszy, w tym 2 medium; wszystkie zastosowane w commicie 0aa5e6d)
- findings:
  - `[low]` `[reject]` (blind-hunter 1, edge-case 1) `--latest` dla każdego stabilnego tagu, także z `release/*`, może oddać „latest” starszej linii — intencja i reguła P6 („jedna linia stabilna naraz”, Notes biletu) każą jawnie ustawić `--latest` dla wersji bez sufiksu; warunek (łatka starej linii po nowszym stabilnym) wyklucza P6; poprawka to nowa logika porównania wersji, poza intencją.
  - `[low]` `[patch]` (blind-hunter 2, edge-case 3) `docs/release.md` nie mówi, że tag testowy też musi leżeć na `master`/`release/*` — dopisane zdanie.
  - `[low]` `[patch]` (blind-hunter 3) dokument nie mówi, jak wyjść z błędu kroku 2 — dopisany akapit (wypchnij gałąź i uruchom bieg ponownie albo skasuj tag; gałąź i tag w jednym `git push`).
  - `[low]` `[patch]` (blind-hunter 4, verification-gap other) zdanie o „dacie commita” i bardzo długa linia — przepisane, zawinięte; zdanie opisuje teraz tylko, że `--latest` nie zależy od reguły GitHuba.
  - `[medium]` `[patch]` (blind-hunter 5, edge-case 5) symulator nie miał wiersza dla tagu na starszym commicie `master` ani dla kodu 128 z `merge-base` — dodane wiersze `master-old` i `unknown-tag`.
  - `[false]` `[reject]` (blind-hunter 6) test wymaga `pwsh` i `git` w kategorii `Category!=Desktop` — ten sam wzór ma `RunGatesSelfTestTests`; brak `pwsh` daje czytelny `XunitException`; to decyzja planu (Design Notes).
  - `[low]` `[patch]` (blind-hunter 7) test używał `-File`, runner GitHub `-command ". '{0}'"` — przełączone na `-Command` jak runner (`RunnerArguments`).
  - `[low]` `[reject]` (blind-hunter 8) `OriginStep` powiela tekst kroku — ten sam wzór co `GateStep` z planu; rozjazd daje czerwony test z komunikatem kotwicy, nie cichy błąd.
  - `[low]` `[reject]` (blind-hunter 9) `OriginProblems` sprawdza tylko jedną linię `exit 1` — zachowanie dowodzi symulator (8+ wierszy); wzmocnienie reguły tekstu to dodatkowa złożoność bez nazwanej szkody.
  - `[false]` `[reject]` (blind-hunter 10) `OriginProblems` rzuca wyjątek przy braku `with:` — `Child` przyjmuje `null`; wiersze `checkout-shallow` i `A_strange_file_gives_problems_and_no_exception` przechodzą na zielono.
  - `[low]` `[reject]` (edge-case 2) każda gałąź `release/*` przepuszcza tag — intencja ticketu mówi dokładnie „`origin/release/*`”; dopasowanie wersji do gałęzi to nowa reguła poza intencją.
  - `[low]` `[reject]` (edge-case 4) zmienne `GIT_DIR` itd. w środowisku testu — nie ma takiego uruchomienia w tym repo; poprawka to dodatkowa logika bez pokazanego przypadku.
  - `[medium]` `[patch]` (verification-gap 1) żaden test nie sprawdzał, że `@flags` trafia do `gh release create` — dodany test `The_publish_step_passes_the_flags_for_the_version_to_gh` z atrapą `gh`.
  - `[false]` `[reject]` (intent-alignment: `GITHUB_REF` zamiast `github.sha`) — opis, nie błąd; decyzja planu (Design Notes): `merge-base` dochodzi do commitu także przez tag adnotowany, sprawdzone na ALDER.
  - `[low]` `[reject]` (intent-alignment: symulator na syntetycznym repo, nie na klonie z `actions/checkout`) — że `fetch-depth: 0` na biegu z tagiem daje `refs/remotes/origin/*`, to założenie ticketu (Assumption), sprawdzane przez użytkownika przy następnym wydaniu (`live checks off`); zapisane jako ryzyko szczątkowe.
  - `[low]` `[reject]` (intent-alignment: wymaga `fetch-depth: 0`, nie akceptuje jawnego fetcha) — plan wybrał jedną z dwóch dozwolonych dróg (Design Notes: bez `git fetch`).
  - `[low]` `[reject]` (intent-alignment: krok 2 w dokumencie to dwa zdania) — mieści się w „krótko”; przesunięcie numeracji jest w planie.
  - `[low]` `[reject]` (intent-alignment: test publikacji `Steps()[^1]` bez zmiany) — plan i Notes zakładały, że może się zmienić; nie wymagał zmiany, bo kroki po nim nie przybyły.
  - `[false]` `[reject]` (intent-alignment: reguły przypinają dokładny tekst) — odpowiada kryterium 6 biletu (reguły pilnują tekstu); brak szkody.
  - `[low]` `[reject]` (intent-alignment: wymóg `git` i `pwsh` na maszynie testowej) — jak wiersz blind-hunter 6.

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

**Wyniki biegów (dev, ALDER, 2026-12-05; logi w `%TEMP%\mediastation-briefs\`):**
- Czerwony: `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"` na starym `release.yml`, commit `3c19967` plus nowe testy w drzewie roboczym -- exit 2, 50 testów, 23 czerwone (asercje, 0 błędów kompilacji); `backlog-33-dev-red.log`; nazwy w Implementation Notes.
- Zielony: ten sam filtr po zmianie `release.yml`, drzewo robocze nad `3c19967` (kod w commicie `eb5b7fa`) -- exit 0, 50/50; `backlog-33-dev-green.log`.
- `dotnet build -c Release` na drzewie nad `3c19967` (kod w `eb5b7fa`) -- exit 0, 0 błędów, 18 ostrzeżeń (żadne z `ReleaseWorkflowTests.cs`); `backlog-33-dev-build.log`.
- Zielony po review: ten sam filtr, commit `0aa5e6d` -- exit 0, 54/54; `backlog-33-dev-green2.log`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-33` na commicie `0aa5e6d` -- exit 0, `GATE PASS`; `dotnet-test` 6111 zielonych, 0 czerwonych, 110 wykluczonych (Desktop); vitest 2452, node 44, self-testy 2538, checks 1212; `backlog-33-dev-test-1.log` (pełny wynik; gdy pierwszy bieg bramki zatrzymałem po zmianie testów w jego trakcie, nie liczy się). Czerwonych testów: brak.
- `actionlint`: brak na ALDER (`which actionlint`), nie uruchomiony.

**Live (not-applicable: live checks off):**
- Bieg `release` z tagiem z obcej gałęzi zatrzymuje się na nowym kroku; tag z `master` i z `release/*` przechodzi; wydanie stabilne ma znacznik „Latest”, a prerelease go nie ma -- `not-applicable`, powód `live checks off` (bez sieci; użytkownik sprawdza przy następnym wydaniu, `ci.yml` po pushu użytkownika sprawdza bramkę).

## Auto Run Result

Status: built. Dev na ALDER, baza `c33c34ec061d48266ed0c987c041b283e54a0c22`; commity kodu `eb5b7fa` i `0aa5e6d`.

**Zmiana:** `release.yml` sprawdza zaraz po kroku wersji, że commit tagu leży na `origin/master` albo `origin/release/*` (`git merge-base --is-ancestor`, checkout z `fetch-depth: 0`), a wydanie stabilne dostaje jawnie `--latest`, wydanie z sufiksem tylko `--prerelease`.

**Pliki:**
- `.github/workflows/release.yml` -- `fetch-depth: 0`, krok `Check that the tag is on master or a release branch`, `else { $flags += '--latest' }`, zdanie w nagłówku.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguły `Origin` i `Latest`, rozszerzona `Order`, 10 nowych wierszy zepsutych kopii, symulator kroku (10 wierszy, prawdziwe `pwsh` i `git` w `%TEMP%`), test przekazania flag do `gh` z atrapą.
- `docs/release.md` -- warunek gałęzi tagu, wypchnięcie gałęzi przed tagiem, odzyskiwanie po błędzie kroku 2, nowy krok 2 na liście, reguła „latest”.

**Review (thorough, 4 soczewki):** 20 wyników; 6 poprawek zastosowanych (2 medium: wiersze `master-old` i `unknown-tag` symulatora, test flag `gh`; 4 low: trzy zdania w dokumencie, `-Command` jak runner), 0 odroczonych, 14 odrzuconych z powodem w Review Triage Log. Wynik odrzucony warty uwagi dla użytkownika: `--latest` dla każdego stabilnego tagu, także z `release/*`, jest wprost decyzją biletu i reguły P6 (jedna linia stabilna naraz).

**Weryfikacja:** patrz `## Verification`; `GATE PASS` na `0aa5e6d`, 54/54 `ReleaseWorkflowTests`. Punkty live: `not-applicable`, powód `live checks off`.

**Zalecenie przeglądu następczego:** `true`. Dwie poprawki medium zastosowane w pierwszym przebiegu; niezweryfikowane niezależnie: nowy test z atrapą `gh.cmd` (`The_publish_step_passes_the_flags_for_the_version_to_gh`) i wiersze `master-old`, `unknown-tag` (przeszły w bramce, ale nikt ich nie przejrzał).

**Ryzyka szczątkowe:**
- Założenie biletu: `actions/checkout` z `fetch-depth: 0` na biegu z tagiem daje `refs/remotes/origin/master` i `origin/release/*`. Symulator buduje te refy ręcznie. Sprawdza to dopiero następne wydanie użytkownika.
- `actionlint` nie był uruchomiony (brak na ALDER).
- Pierwszy `dotnet test --filter ...ReleaseWorkflowTests` bez `--project` nie był próbowany; runner przyjął `--project`.

## Independent review

Review na ALDER (`ALDER`, płyta `B760 Pro RS/D4`), 2026-12-05, sesja „Review backlog-33” (`bmad-review`, pełny przegląd). Diff gałęzi do bazy `c33c34ec061d48266ed0c987c041b283e54a0c22` (bez `_bmad-output`), commit kodu `0aa5e6d`. Soczewki: adversarial (14 wyników), edge-case-hunter (11 wyników, z tego 3 `claim`), verification-gap (0 wyników: każda nazwana regresja kroku i flag ma test, który ją łapie; 54/54 na `0aa5e6d`). Editorial (structure, prose) nie biegły: treść to diff kodu. Nie ufałem sekcji `## Review Triage Log` ani ryzykom z `## Auto Run Result`.

### Triage

Wyniki, które powtarzają się w kilku soczewkach, mają jeden wiersz (A = adversarial, E = edge-case-hunter).

- `[patch]` (A2) atrapa `gh` dziedziczy `GH_TOKEN`, `GH_REPO`, `GH_HOST`: gdyby `pwsh` nie wybrał atrapy, prawdziwy `gh release create` mógł dojść do prawdziwego repo — test ustawia `GH_HOST=stub.invalid`, `GH_REPO=stub.invalid/none/none` i fałszywe tokeny (`GH_TOKEN`, `GITHUB_TOKEN`, `GH_ENTERPRISE_TOKEN`).
- `[patch]` (A4, E5, E-claim 2) atrapa zapisywała `%*` w jednej linii, a test dzielił ją spacjami: granice argumentów, `--title` i kolejność nie były sprawdzane — atrapa zapisuje każdy argument w osobnej linii; test porównuje dokładną listę `release create v<wersja> <zip> <sha256> --verify-tag --title "MediaStation <wersja>" --generate-notes <flaga>` (`SequenceEqual`). Dowód mutacją: `--title` rozbity na dwa argumenty daje 2 czerwone wiersze (`backlog-33-review-test-2.log`).
- `[patch]` (A6, E3) `git` i `pwsh` testu dziedziczą `GIT_DIR`, `GIT_WORK_TREE` itd. i hooki z globalnego configu: `update-ref` mógł nadpisać refy prawdziwego repo — `RunProcess` usuwa zmienne położenia gita (`GitLocationVariables`), `Git` dodaje `-c core.hooksPath=no-hooks`. (Zmiana zdania wobec odrzutu E4 w Review Triage Log: koszt to kilka linii, a szkoda — nadpisany `origin/master` dewelopera — jest konkretna.)
- `[patch]` (E2) `Git` zwracał stdout ze stderr: ostrzeżenie gita weszłoby do SHA — `RunProcess` zwraca stdout i stderr osobno; `Git` zwraca tylko stdout.
- `[patch]` (E4) apostrof w ścieżce `%TEMP%` (np. w nazwie profilu) psuł `-Command ". '<plik>'"` — `RunnerArguments` podwaja `'`.
- `[patch]` (A8) porównanie komunikatu zależało od zawijania (także w środku słowa) i od kolorów `pwsh` — porównanie bez sekwencji ANSI i bez białych znaków.
- `[patch]` (A13, E8) symulator nie miał wiersza z dwiema gałęziami `release/*`, gdzie tag jest tylko na drugiej (pętla przerwana po pierwszej gałęzi przechodziła) — wiersz `release-second`. Dowód mutacją: `break` w pętli daje czerwone `release-second`, `release-1.2`, `release-nested` (`backlog-33-review-test-3.log`). Komentarz przy `releasefoo` mówi, jaką mutację łapie (glob `release*`).
- `[patch]` (E7) gałąź błędu `git for-each-ref` nie miała wiersza — wiersz `not-a-repo` (katalog bez repo, `GIT_CEILING_DIRECTORIES` zatrzymuje szukanie repo wyżej; komunikat `git for-each-ref failed with exit code`).
- `[patch]` (A7, E-claim 3) wiersz `shallow` nie buduje płytkiego klonu, tylko checkout bez `origin/master` — nazwa zmieniona na `no-origin-master`, komentarz mówi, co wiersz pokazuje.
- `[patch]` (A11, E-claim 1) reguła `Order` sprawdzała tylko `version < origin < dotnet`, a komunikat i plan mówią „zaraz po wersji” — reguła wymaga `origin == version + 1`.
- `[patch]` (A10) dokument może sugerować, że sprawdzenie to kontrola dostępu — `docs/release.md`: zdanie, że sprawdzenie zatrzymuje tylko pomyłki; kto może wypchnąć `release/*`, ten je przejdzie.
- `[patch]` (A14) rada `git push origin master v1.2.3` nie jest atomowa — `docs/release.md`: `git push --atomic origin master v1.2.3`.
- `[defer]` (A9) krok sprawdza commit tagu z `$env:GITHUB_REF`, a pakiet powstaje z commitu checkoutu; tag przesunięty (`git push -f`) między pushem a checkoutem mógłby dać różne commity — `DW-NEW-backlog-33-1`. Zmiana na `HEAD` zmienia decyzję planu (Design Notes) i symulator; rzadki przypadek, poza intencją biletu.
- `[reject]` (A1, E1) `--latest` dla każdej wersji stabilnej, też łatki starej linii z `release/*` — decyzja biletu i reguła P6 (jedna linia stabilna naraz, przyjęta przez użytkownika 2026-12-05); poprawka to nowa logika porównania wersji, poza intencją.
- `[reject]` (A3) atrapa `gh.cmd` nie działa poza Windows — `ci.yml` i `release.yml` biegną na `windows-latest`, aplikacja i testy są tylko na Windows.
- `[reject]` (A5, E6) atrapa zawsze daje 0, więc linia `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }` nie ma testu — linię dopisaną przez GitHub po skrypcie (`exit $LASTEXITCODE`) test też odtwarza, więc wiersz z kodem 7 przechodzi także bez tej linii; test nie dowodziłby niczego nowego.
- `[reject]` (A12) reguły tekstu `Origin` dają się oszukać tekstem w komentarzu — to reguły tekstu z kryterium 6 biletu; zachowanie prawdziwego kroku sprawdza symulator (12 wierszy).
- `[reject]` (A7, część o obciętej historii, np. `fetch-depth: 50`) — reguła `Origin` wymaga `fetch-depth: 0` (wiersze `checkout-shallow`, `checkout-depth-1`).
- `[reject]` (E8, wiersz „tag na `master` i na `release/*`”) — wiersz `master` już przechodzi przez pierwszą gałąź listy; kolejność pętli pokrywa `release-second`.
- `[reject]` (E-claim 3, część o układzie refów `actions/checkout` na runnerze) — to już ryzyko szczątkowe w `## Auto Run Result`; live checks off.

### Deferred

- `DW-NEW-backlog-33-1`: Krok `Check that the tag is on master or a release branch` sprawdza commit `$env:GITHUB_REF`, nie commit checkoutu (`HEAD`).
  origin: ticket backlog-33, niezależny review, 2026-12-05 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
  location: `.github/workflows/release.yml`, krok `Check that the tag is on master or a release branch` (`git merge-base --is-ancestor $env:GITHUB_REF $branch`)
  source_spec: `_bmad-output/backlog/story-release-yml-tag-spoza-master-i-release-zatrzymuje-workflow-plan.md` (Design Notes, `## Independent review`)
  severity: low (wymaga przesunięcia tagu przez `git push -f` w czasie między pushem a checkoutem albo ponownego biegu po przesunięciu tagu)
  reason: Pakiet powstaje z commitu checkoutu, a krok sprawdza commit, na który wskazuje tag w chwili kroku. Po przesunięciu tagu te commity mogą być różne. Możliwa poprawka: `git merge-base --is-ancestor HEAD $branch` albo asercja `(git rev-parse "$env:GITHUB_REF^{commit}") -eq (git rev-parse HEAD)`; symulator wtedy robi checkout commitu tagu. Plan wybrał `GITHUB_REF` świadomie (Design Notes), więc zmiana to nowa decyzja.
  owner: backlog (Backlog Lead decyduje, czy robi ticket)

### Weryfikacja review (ALDER, 2026-12-05; logi w `%TEMP%\mediastation-briefs\`)

- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ReleaseWorkflowTests"` po poprawkach — exit 0, 56/56, 0 pominiętych; `backlog-33-review-test-1.log`.
- Mutacja 1 (tymczasowo w `release.yml`, przywrócona `git checkout`): `--title` rozbity na `'MediaStation', "$env:VERSION"` — exit 2, czerwone 2 wiersze `The_publish_step_passes_the_flags_for_the_version_to_gh`; `backlog-33-review-test-2.log`.
- Mutacja 2: `break` na końcu pętli kroku — exit 2, czerwone `release-second`, `release-1.2`, `release-nested` symulatora (i 4 wiersze zepsutych kopii, bo kotwica `OriginStep` nie pasuje); `backlog-33-review-test-3.log`.
- Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-33-review` na drzewie z poprawkami review — exit 0, ostatnia linia `GATE PASS`; `DOTNET passed=6113 failed=0 skipped=0 desktopExcluded=110`, vitest 2452, node 44, self-testy 2538, checks 1212 (`skipped=30` to te same 30 wykluczeń Desktop co `CHECKS desktopExcluded=30`, jak w biegu dev na `0aa5e6d`); `backlog-33-review-merge-gate.log`. Brak czerwonych kroków i testów.
- Self-test bramki: nie uruchomiony (bez zmian w kodzie bramki).
- Live (bieg `release` na GitHubie): `not-applicable`, powód `live checks off`.
