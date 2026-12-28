---
title: 'CI repo z kodem mieści się w puli minut prywatnego repo'
type: feature
ticket: '2'
created: '2026-12-27'
status: built
baseline_revision: 'c3a04610b9356b04cf6f99a97e17504536308011'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - .github/workflows/ci.yml
  - .github/workflows/release.yml
  - tools/run-gates.ps1
  - docs/release.md
warnings: []
deferred:
  - summary: >-
      Zawieszony krok z dużym limitem czasu trzyma mutex bramki dłużej niż domyślne czekanie innej bramki i niż limit czasu sesji (DW-NEW-5.2-1).
    evidence: |-
      Limit kroku to 2 razy czas na dwóch rdzeniach, a lokalna bramka używa tych samych limitów. -MutexWaitMinutes ma domyślnie 120, a instrukcje sesji mówią o 90 min lub więcej.
    location: >-
      tools/run-gates.ps1 ($stepTable, -MutexWaitMinutes)
    severity: medium
  - summary: >-
      DW-NEW-5.2-2: z szacunkiem ok. 138 min na bieg 1200 minut Windows prywatnego repo mieści ok. 8 pełnych biegów ci.yml, mniej niż 13 biegów z grudnia 2026.
    evidence: |-
      Suma kroków szacunku to 8224 s (docs/release.md, "Gate time on two cores"). AD-33 zakłada 45-90 min bramki na 2 vCPU i 420-780 min na miesiąc.
    location: >-
      docs/release.md, AD-33 ("CI w prywatnym repo")
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E05-REQ-07, E05-REQ-08, E05-REQ-09, E05-REQ-10, INV-8, OKR-5

**Problem:** `ci.yml` biegnie przy każdym pushu, a `release.yml` powtarza całą bramkę. Prywatne repo ma ok. 1200 minut Windows na miesiąc i runner z 2 vCPU, a limity czasu pochodzą z runnera z 4 vCPU.

**Approach:** `ci.yml` dostaje węższe wyzwalacze, filtr ścieżek i `concurrency`. `release.yml` pomija bramkę tylko wtedy, gdy nowy skrypt znajdzie zielony bieg `ci.yml` tego samego commita. Limity wynikają z jednego pomiaru bramki na dwóch rdzeniach ALDER, zapisanego w `docs/release.md`.

## Boundaries & Constraints

**Always:**
- INV-8: bez zmian zostają zestaw i kolejność kroków bramki, bramka przed scaleniem na ALDER, kontrola tagu na `master` albo `release/**` i sposób publikacji.
- Workflowy wołają bramkę tylko z `-Ref`.
- Każda niepewność w `release.yml` uruchamia bramkę. Tylko pewny zielony bieg ją pomija.
- Liczy się tylko bieg ze zdarzenia `push`. Bieg `pull_request` testuje commit scalenia, więc testuje inne drzewo.
- `release.yml` nie ma `concurrency`.
- Testy workflowów to listy dozwolonych elementów (AD-20). Każda reguła ma zepsutą kopię, która ją czerwieni.
- Testy wywołują tylko zaślepkę `gh`.
- Nową wartość `timeout-minutes` zatwierdza Program Lead przed scaleniem. Dev podaje ją pod `Open` razem z pomiarem.

**Never:**
- `git push`, tag, prawdziwe `gh`, zmiana na GitHubie, live check, aplikacja, Edge z oknem, konto Netflix.
- Self-hosted runner, płatne minuty, większy runner, skracanie testów, budżet całej bramki (DW-410), nowy krok bramki albo nowy czysty check.
- `Settings.cs`, Updater i nowy adres domyślny (bilet 5.3); zmiana `tools/publish-release.ps1`; osobny job publikacji (DW-629); DW-626.
- Zmiana reguł w AD-20 i AD-33. Dev zmienia w AD-20 tylko wartości limitów. Opis CI w AD-20 idzie pod `Open` do Winstona.
- Niezacommitowane pliki głównego checkoutu (`tools/live-run.ps1`, `tools/drift-probe*`).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E05-REQ-07 | Wyzwalacze | Prawdziwy `ci.yml` | `push` tylko dla `master` i `release/**`, `pull_request`, ten sam filtr w obu | brak |
| E05-REQ-07 | Zły wyzwalacz | Kopia z `branches: ['**']`, bez `release/**`, z `tags`, z `paths-ignore`, z różnymi filtrami | Test czerwony | Nazwa problemu |
| E05-REQ-07 | Filtr: pominięte | Tylko `_bmad-output/x.md` albo `docs/user/a.md` | Filtr nie wybiera pliku | brak |
| E05-REQ-07 | Filtr: czytane | `DESIGN.md` z UX, `docs/driver-hotfix.md`, `docs/release.md`, `src/**`, `.github/**` | Filtr wybiera plik | brak |
| E05-REQ-07 | Zły filtr | Kopia bez wzorca `DESIGN.md`, z tym wzorcem przed negacją, z `!docs/**` | Test czerwony | Ścieżka pliku i plik, który ją czyta |
| E05-REQ-07 | Nowy odczyt | Tekst testu z odczytem pominiętego pliku, C# i TypeScript | Test czerwony | Jak wyżej |
| E05-REQ-07 | Jeden bieg | Prawdziwy `ci.yml` | Grupa z AD-20 i `cancel-in-progress: true` | brak |
| E05-REQ-07 | Zła grupa | Kopia bez `concurrency`, z inną grupą, z `false`; `release.yml` z `concurrency` | Test czerwony | Nazwa problemu |
| E05-REQ-08 | Zielony bieg | `completed`, `success`, `push`, ten sam SHA | Wyjście `run=<id>`; numer biegu w logu; bramka pominięta | brak |
| E05-REQ-08 | Zielony i czerwony | Dwa biegi `push` tego SHA, jeden zielony | Jak wyżej, numer zielonego | brak |
| E05-REQ-08 | Bieg niezielony | `failure`, `cancelled`, `timed_out`, `skipped` | Brak wyjścia `run`; bramka biegnie | Powód w logu, kod 0 |
| E05-REQ-08 | Bieg trwa | `in_progress` albo `queued` | Jak wyżej | Jak wyżej |
| E05-REQ-08 | Brak biegu | Pusta lista | Jak wyżej | Jak wyżej |
| E05-REQ-08 | Obcy bieg | Zielony `pull_request`, inny SHA albo inny plik workflowu w odpowiedzi | Jak wyżej | Jak wyżej |
| E05-REQ-08 | Błąd zapytania | `gh` kończy się błędem, nie ma `gh`, odpowiedź nie jest JSON albo nie ma `workflow_runs`, `git` zawodzi | Jak wyżej | Jak wyżej |
| E05-REQ-09 | Limity | Tabela pomiaru w `docs/release.md` | Limity w skrypcie i w obu workflowach równe wzorom z Design Notes | Test podaje krok i oczekiwaną wartość |

</intent-contract>

## Code Map

- `.github/workflows/ci.yml` -- wyzwalacze l. 6–9, komentarz limitu i `timeout-minutes: 90` l. 17–19, nagłówek l. 1–3. Kroki bez zmian (sześć).
- `.github/workflows/release.yml` -- `permissions` (tylko `contents: write`), `timeout-minutes: 90`, krok „Run the gate” (bez `if`), krok artefaktu zaraz po bramce. Artefakt ma `failure() || cancelled()`, więc przy pominiętej bramce nie biegnie. Nagłówek l. 1–6.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- reguły `Rules`, kopie `Break`, oczekiwania `Expect`. Do zmiany: `ForbiddenText` (słowo `concurrency`), `AllowedWorkflowKeys`, `TriggerProblems`, `JobProblems` (zakres 30–120; nowa górna granica to 360), `ExpressionProblems` (dozwolone całe linie), wiersze `tags-in-push`, `pull-request-filter`, `no-timeout` (kotwice tekstu) i nazwa testu wyzwalaczy.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- `AllowedSteps`, `AllowedGateStepKeys` (używają go też reguły Edge i Origin, więc bramka potrzebuje własnej listy), `GateStep` (kotwica), `GateProblems`, `OrderProblems`, `Only_the_contents_permission_is_granted_and_it_is_write`. `PublishProblems` zabrania słowa `gh` w innych krokach; ta reguła zostaje i dlatego zapytanie jest w skrypcie. Do użycia: `WriteStepScript`, `RunnerArguments`, `RunProcess`, `Git`, `DeleteDirectory`.
- `tests/MediaStation.Core.Tests/PublishReleaseScriptTests.cs` -- wzór zaślepki: `gh.ps1` w pierwszym folderze `PATH`, `GH_HOST=stub.invalid`, kolekcja z `DisableParallelization`. Nie zmieniaj.
- `tools/run-gates.ps1` -- limity: `$stepTable` l. 191–202, `$pureCheckTable` l. 221–229, `-StepTimeoutMinutes` l. 163. Opisy: l. 14, 125–127, 188–190. Limit w użyciu to mniejsza z dwóch wartości (l. 870).
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- l. 462–570: `RunnerSeconds`, granica 30 min, `timeout == 90`, `The_step_selftests_has_a_time_limit_of_30_min`, dwa testy zawieszonych kroków z biegu 48989339342.
- `docs/release.md` -- l. 3–6 (opis CI), 106 („about 19 minutes”), 133, 180–200 (tag ręczny), 202–222 (kroki workflowu, „5 to 25 minutes”), 289–304 (paczka na PC).
- Pliki, które bramka czyta z pominiętych folderów (odczyt drzewa 2026-12-27): tylko `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md`. Czytają go `OskWindowSourceTests.cs:47`, `web/page/runtime/focus.test.ts`, `web/page/runtime/text-focus.test.ts`, `web/shell/src/tabRunningDot.test.ts`, `web/shell/src/tokens.test.ts`. `docs/user/` jeszcze nie ma.
- Odwołania, które nie są odczytem pliku repo: `BrowserAutomationGuardTests.cs:327` (sztuczna ścieżka), `PublishReleaseScriptTests.cs` (repo tymczasowe), `web/vitest.config.ts:11` (dozwolony folder). `tools/cut-release.ps1`, `tools/release-manifest.ps1` i `tools/osk-overlay-probe/run.mjs` nie biegną w bramce.
- `src/MediaStation.App/MediaStation.App.csproj:90-122` -- `BuildWeb` sam robi `npm ci`, kontrakty i bundle, gdy ich nie ma. Paczka nie potrzebuje więc plików po bramce. Tylko odczyt.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4599` -- DW-417.
- AD-20 w architekturze -- punkty „limity bez budżetu” i „limit `selftests`”.

## Tasks & Acceptance

**Execution:**
- [x] `tools/find-green-ci-run.ps1` -- NOWY skrypt według Design Notes -- jedno miejsce decyzji o pominięciu bramki, które da się uruchomić w teście
- [x] `.github/workflows/release.yml` -- dodaj `actions: read`, krok `ci` tuż przed bramką i `if` bramki (Design Notes); popraw nagłówek i komentarz bramki -- E05-REQ-08
- [x] `tests/MediaStation.Core.Tests/FindGreenCiRunScriptTests.cs` -- NOWY: weź `run` prawdziwego kroku `ci` z `release.yml` i uruchom go z zaślepką `gh` w tymczasowym repo git. Pokryj każdy wiersz E05-REQ-08. Sprawdź też argumenty zapytania (SHA z `HEAD`, plik `ci.yml`), zawartość `GITHUB_OUTPUT` i brak tokena na wyjściu -- dowód bez GitHuba
- [x] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguły: dokładne uprawnienia, krok `ci` (dokładne klucze, env i `run`) tuż przed bramką, dokładne `if` bramki. Zepsute kopie: bramka bez `if`, z `if: false`, z odwróconym warunkiem; krok `ci` nieobecny, po bramce, z dodatkowym kluczem; brak `actions: read`; `actions: write`; `concurrency` -- bramka nie zniknie po cichu
- [x] `.github/workflows/ci.yml` -- wyzwalacze, filtr i `concurrency` (Design Notes); popraw nagłówek -- E05-REQ-07, DW-417
- [x] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- reguły `Triggers` (dokładne listy, równe w obu zdarzeniach), `Concurrency` (dokładna grupa) i `Filter` (Design Notes), z wierszami macierzy E05-REQ-07 -- filtr nie ukryje pliku, który czyta test
- [x] `docs/release.md`, `tools/run-gates.ps1`, `.github/workflows/ci.yml`, `.github/workflows/release.yml` -- dodaj sekcję „Gate time on two cores” z tabelą, szacunkami z Design Notes, zdaniem „Estimate, not measured yet” i poleceniem pomiaru; ustaw limity ze wzorów -- pomiar potrzebuje limitów, które go nie zatrzymają
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- czytaj tabelę z `docs/release.md` w miejsce `RunnerSeconds`. Sprawdź: tabela ma każdy krok i każdy czysty check w obu edycjach; limity w skrypcie, `-StepTimeoutMinutes` i `timeout-minutes` obu workflowów są równe wzorom; jeden i dwa zawieszone kroki kończą się przed limitem joba. Usuń stałe 30 i 90 -- E05-REQ-09
- [x] Obliczenie (w miejsce zadania „Pomiar”, patrz `## Plan Change Log`) -- policz czas każdego kroku na 2 rdzeniach z czasów w logach bramki scalenia na ALDER i biegów CI i wpisz obliczenie z nazwami logów i biegów do `## Implementation Notes` -- E05-REQ-09
- [x] `docs/release.md`, `tools/run-gates.ps1`, `.github/workflows/ci.yml`, `.github/workflows/release.yml` -- zastąp pierwsze szacunki obliczeniem, policz limity od nowa, wpisz źródła, współczynnik, zapas i słowo „szacunek” -- E05-REQ-09
- [x] `docs/release.md` -- opisz nowe CI (wyzwalacze, filtr, pominięcie bramki, kolejność: push, zielony bieg, tag), kontrolę ustawień przed tagiem i sekcję „Publish without the workflow” (Design Notes); usuń „about 19 minutes” i „5 to 25 minutes” -- E05-REQ-08, E05-REQ-10
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w AD-20 wpisz tylko nowe wartości limitów, z datą, `(auto)` i odesłaniem do obliczenia -- decyzja Sofii w Notes biletu
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-417: `status: done` z datą i linia Update -- bilet zamyka ten wpis

**Acceptance Criteria:**
- E05-REQ-07: WHEN zmiana dotyczy tylko `_bmad-output/**` poza `DESIGN.md` albo tylko `docs/user/**`, the system shall nie wybrać żadnego pliku w filtrze `ci.yml`.
- E05-REQ-07: IF kod testów w `tests/` albo `web/` czyta istniejący plik repo, który filtr pomija, THEN `CiWorkflowTests` shall być czerwone i podać ten plik.
- E05-REQ-08: WHEN krok `ci` da wyjście `run`, `release.yml` shall pominąć krok bramki, a paczka, jej kontrola i publikacja shall biec dalej.
- E05-REQ-08: IF krok `ci` nie da wyjścia `run`, THEN `release.yml` shall uruchomić `./tools/run-gates.ps1 -Ref release`.
- E05-REQ-08: WHEN repo nie ma plików po bramce, `tools/package.ps1` shall zbudować paczkę w czystym klonie.
- E05-REQ-09: The system shall mieć w `docs/release.md` czas całej bramki i każdego kroku z biegu `GATE PASS` na dwóch rdzeniach ALDER.
- E05-REQ-09: The system shall mieć limit każdego kroku i joba większy od zmierzonego czasu, z zapasem opisanym w `docs/release.md` i w komentarzu obok liczby.
- E05-REQ-10: The system shall podawać w `docs/release.md` polecenia lokalnej publikacji z parametrami, które ma `tools/publish-release.ps1`.
- INV-8: The system shall mieć te same nazwy, argumenty i kolejność kroków bramki co commit bazowy.

## Implementation Notes

Etap dev, 2026-12-27, ran on ALDER. Commit kodu z szacunkami limitów: `e9a8bf7c`.

**Decyzje (2026-12-27 (auto), Dev 5.2):**
- `tools/find-green-ci-run.ps1` porównuje `path` wzorcem `^\.github/workflows/ci\.yml(@|\z)`. To więcej niż „zaczyna się od”: plik `ci.yml.yml` nie przechodzi.
- `ReleaseWorkflowTests`: bramka ma osobną listę kluczy `AllowedConditionalGateKeys`. Reguły `Edge` i `Origin` nadal nie pozwalają na `if`.
- Reguła `Filter` łączy kolejne literały oddzielone przecinkiem także w TypeScript (`join(root, '_bmad-output', 'backlog')`), nie tylko w C#.

**Biegi testów przed pomiarem** (drzewo jak w `e9a8bf7c`):
- `%TEMP%\mediastation-briefs\5.2-dev-test-1.log`: `CiWorkflowTests`, `ReleaseWorkflowTests`, `FindGreenCiRunScriptTests`; 199 testów, 0 czerwonych, kod 0.
- `%TEMP%\mediastation-briefs\5.2-dev-test-2.log`: filtr z `## Verification`; 286 testów, 0 czerwonych, kod 0. Potem `run-gates.ps1 -SelfTest` w Windows PowerShell 5.1 i w PowerShell 7: `SELFTEST PASS (55 cases)`, kod 0.

**Po przeglądzie** (commit `5c5743a6`): `%TEMP%\mediastation-briefs\5.2-dev-test-3.log`: filtr z `## Verification`; 291 testów, 0 czerwonych, kod 0.

**Paczka w czystym klonie** (E05-REQ-08): świeży klon z `5c5743a6`, `tools/package.ps1 -Version 0.0.0-test.52` pod mutexem, kod 0, ostatnia linia `…\ms-pkg-5.2\MediaStation-0.0.0-test.52-win-x64.zip`. Klon i folder paczki usunięte.

**Pomiar na 2 rdzeniach: nie wykonany.** Skrypt `%TEMP%\mediastation-briefs\5.2-measure.ps1` czekał od 15:21 w kolejce mutexu i nie ruszył. Ticket Lead zatrzymał go o 16:00 (decyzja Initiative Leada, 2026-12-27 (auto)): pomiar zaczyna się dopiero po zgodzie Epic Leada.
- Co jest dziś wyliczeniem: wszystkie czasy w tabeli `docs/release.md` to szacunki, a limity kroków i `timeout-minutes: 350` to wyliczenia ze wzorów na tych szacunkach. Nic nie pochodzi z pomiaru.
- Krótsza droga: nie ma. E05-REQ-09 wymaga czasu całej bramki i każdego kroku z biegu `GATE PASS`. Trzy długie kroki (`selftests`, `dotnet-test`, `npm-test-edge`) dają większość czasu, więc biegi pojedynczych kroków nie są krótsze niż jeden bieg bramki.
- Po zgodzie: nowy klon z końcowego kodu, usunięcie plików spod filtra i commit w klonie, `5.2-measure.ps1`, potem `%TEMP%\ms52-dev\apply_measure.py <log> <sekundy>` (tabela, limity w skrypcie i w workflowach, zdanie o pomiarze i o liczbie biegów), limity w AD-20 i nowa bramka.

### Próba 2 (2026-12-28, ran on ALDER)

**Obliczenie czasu na 2 rdzeniach (E05-REQ-09). To szacunek, nie pomiar.**
- Źródła: czasy kroków z biegów `ci.yml` 49750872416, 51779111288, 51861799793, 52159626217 i 52231283453 (runner publicznego repo, 4 vCPU; `gh run view --log`) i z logów bramki scalenia na ALDER w `%TEMP%\mediastation-briefs\`: `2.7-merge-gate-2.log`, `2.8-merge-gate-2.log`, `3.2-merge-gate.log`, `3.3-merge-gate-2.log`, `3.4-merge-gate.log`, `4.4-merge-gate-1.log`, `4.4-merge-gate-2.log`, `5.1-merge-gate-1.log`, `6.1-merge-gate-1.log`, `backlog-63-merge-gate.log`, `backlog-64-merge-gate-1.log`, `backlog-66-merge-gate-1.log`, `backlog-66-merge-gate-2.log`. Żaden krok nie był dłuższy na ALDER niż w CI.
- Przeliczenie: czas na 2 rdzeniach = 2 × najdłuższy czas kroku. Zapas: limit kroku = 2 × ten czas, w górę do 5 min, co najmniej 5 min; job = 2 × suma + 15 min, w górę do 10 min.
- Najdłuższe czasy (s): `dotnet-test` 710,9; `dotnet-list-desktop` 3,4; `npm-ci` 14,1; `npm-contracts` 6,0; `npm-build-shell` 9,0; `npm-typecheck` 7,1; `npm-test` 62,4; `npm-test-edge` 631,9; `selftests` 1801; `check-checks-module` 240,2 i 192,7; `check-run-entries` 42,1 i 38,3; `check-dpad-verdict` 31,3 i 25,2; `check-watch-keys-prompt` 123,2 i 118,8; `check-dpad-title-steps` 6,6 i 6,7; `check-dpad-login-step` 7,4 i 7,6; `check-log-append` 10,7 i 6,5; `coverage-map` 8,9. Czasy na 2 rdzeniach i limity: tabela w `docs/release.md`.
- Wynik: suma 8224 s; job 2 × 8224 s + 15 min = 289,1 min → `timeout-minutes: 290`; największy limit kroku 125 min (`selftests`) = `-StepTimeoutMinutes`; jeden bieg ok. 138 min.
- `selftests` 1801 s to dolna granica: w biegu 52231283453 limit 30 min zatrzymał krok. Artefakt (`%TEMP%\mediastation-briefs\ci-red-2\artifact\selftests.out.tmp`, zapisał go Ticket Lead) ma wszystkie 58 self-testów checków w 1534,7 s; `node --test` jeszcze biegł.
- Czerwone CI na `master` (be7bc8c1) ma tę przyczynę: limit 30 min kroku `selftests`. Po scaleniu biletu limit to 125 min.
- Pierwszy bieg `ci.yml` w prywatnym repo daje prawdziwe czasy. Ta pozycja E05-REQ-09 jest otwarta w akceptacji epiki, nie spełniona.

**Scalenie `master`:** `a62c435c`; jeden konflikt w `deferred-work.md`, zostały obie strony.

**Po przeglądzie:** `e27cb632` (poprawki), `26a918a2` (nowe czasy z biegu 52231283453).

## Plan Change Log

### 2026-12-28 — obliczenie w miejsce pomiaru (Dev 5.2 #2, ran on ALDER)
- Przyczyna: reguła użytkownika z 2026-12-28 (`83e6fce9`): pełna bramka biegnie tylko przy scaleniu i w CI, także nie po to, aby zmierzyć czas. Decyzja Initiative Leada (2026-12-28 (auto)) i zmiana Sofii na `master` (`d5d641d1`, scalona do gałęzi w `a62c435c`): E05-REQ-09 żąda obliczenia oznaczonego jako szacunek; pomiar daje pierwszy bieg CI w prywatnym repo.
- Zmienione: zadanie „Pomiar” i część „Pomiar” w Design Notes są zastąpione obliczeniem. W `<intent-contract>` (tylko do odczytu) zdania o „jednym pomiarze bramki na dwóch rdzeniach” (Approach), wiersz E05-REQ-09 macierzy i w Acceptance Criteria dwa kryteria o zmierzonym czasie czyta się jako „czas z obliczenia”. Kryterium o `GATE PASS` na dwóch rdzeniach nie jest spełnione: to otwarta pozycja akceptacji epiki (krok 10).
- Stan, którego to unika: limity z liczb wziętych bez źródła (pierwsze szacunki: 900, 1050, 3600 s) i osobny bieg bramki, którego reguła zabrania.
- KEEP: wzory limitów, tabela w `docs/release.md` jako jedyne źródło liczb dla `RunGatesScriptTests`, reguły workflowów i filtra bez zmian.

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 34 findings — high 0, medium 7, low 19, false 8, maybe-false 0
- Przegląd czytał diff sprzed końca pomiaru, więc tabela w `docs/release.md` miała wtedy szacunki, a AD-20 stare wartości.
- findings:
  - `[false]` `[reject]` Blind: limity to szacunki, AD-20 bez zmian — stan pośredni; zadania „Pomiar”, „zastąp szacunki” i AD-20 są w tym samym biegu przed finalizacją.
  - `[low]` `[patch]` Blind: tagowany commit może nie mieć biegu `ci.yml` — `docs/release.md` mówi teraz, kiedy biegu nie ma; bramka wtedy biegnie.
  - `[low]` `[patch]` Blind: `gh run list` pokazuje też biegi `pull_request` — dodane `--event push`.
  - `[low]` `[patch]` Blind: po wyczerpaniu minut biegi nie czekają — dokumentacja GitHub mówi „usage is blocked” (odczyt 2026-12-27); zdania w `docs/release.md` poprawione.
  - `[low]` `[patch]` Blind: lokalny tag może być stary — `git fetch origin +refs/tags/v1.2.3:refs/tags/v1.2.3` zamiast `ls-remote`.
  - `[medium]` `[defer]` Blind: zawieszony krok z dużym limitem trzyma mutex bramki, a instrukcje sesji mówią „60 min or more” — `DW-NEW-5.2-1`.
  - `[low]` `[patch]` Blind: reguła `Filter` nie czyta `.mjs` ani `tools/` — dodane `.mjs`, `.mts`, `.js` w `web/`; `tools/` poza intencją (E05-REQ-07 mówi o `tests/` i `web/`), a pomiar w klonie bez pominiętych plików sprawdza odczyty bramki.
  - `[medium]` `[patch]` Blind: reguła `Filter` nie widzi ścieżek z interpolacją ani z `/` z przodu — `PathPrefix` w `CiWorkflowTests` i nowe wiersze testu.
  - `[low]` `[reject]` Blind: dwa całe pliki poza regułą `Filter` — to dane samej reguły i repo tymczasowe; lista pojedynczych ścieżek dodaje utrzymanie bez dzisiejszej szkody.
  - `[low]` `[reject]` Blind: `release/x.y` na tym samym SHA anuluje bieg `master` — grupę `ci-<sha>` narzuca AD-20 i intencja; wynik dla tego commita i tak powstaje.
  - `[low]` `[patch]` Blind: brak liczby biegów na miesiąc — do dopisania obok zmierzonej tabeli w `docs/release.md`, razem z pomiarem.
  - `[low]` `[patch]` Blind: kroki lokalnej publikacji bez warunku stopu, a stary `MediaStation-Setup.exe` w `artifacts` poszedłby do wydania — zdanie „Stop when a command fails” i usunięcie `artifacts`.
  - `[low]` `[patch]` Blind: `tools/cut-release.ps1` dalej mówi „about 19 min” — czas usunięty z pomocy.
  - `[medium]` `[patch]` Edge: prefiks `${root}/` albo `/` omija regułę — jak wiersz Blind o interpolacji.
  - `[low]` `[patch]` Edge: glob albo `{name}` pod pominiętym folderem nie jest plikiem ani folderem — ścieżka kończy się przed takim segmentem i wskazuje folder.
  - `[low]` `[patch]` Edge: odczyt z `.mjs`, `.js`, `.csproj`, `tools/` — jak wiersz Blind o `.mjs`.
  - `[low]` `[reject]` Edge: wyjątek na cały plik — jak wiersz Blind o dwóch plikach.
  - `[low]` `[reject]` Edge: literał regex w TypeScript może przesunąć tokenizer — napisy `'` i `"` kończą się w linii; poprawka wymaga rozpoznawania literałów regex.
  - `[medium]` `[defer]` Edge: krok 120 min i `-MutexWaitMinutes` 120 — w `DW-NEW-5.2-1`.
  - `[low]` `[reject]` Edge: `gh api` bez limitu czasu — `gh` ma własne limity HTTP, job ma limit; własny proces z zabiciem to nowa złożoność.
  - `[low]` `[patch]` Edge: stary lokalny tag — jak wiersz Blind o tagu.
  - `[false]` `[reject]` Edge: szacunki czytane jak pomiary — stan pośredni, jak pierwszy wiersz.
  - `[false]` `[reject]` Edge: AD-20 nadal mówi 90 min — stan pośredni; zadanie AD-20 jest w tym biegu.
  - `[medium]` `[patch]` Edge: odczyt z interpolacją nie jest wykryty — jak wiersz Blind o interpolacji.
  - `[medium]` `[patch]` Verification: reguła `Filter` nie widzi napisów składanych — jak wyżej.
  - `[low]` `[patch]` Verification: reguła `Filter` nie czyta `.mjs` i `.mts` — jak wyżej.
  - `[false]` `[reject]` Verification: E05-REQ-09 bez pomiaru — stan pośredni.
  - `[low]` `[reject]` Verification: `PublishReleaseScriptTests.cs` poza regułą w całości — jak wiersz Blind o dwóch plikach.
  - `[false]` `[reject]` Intent: brak pomiaru — stan pośredni.
  - `[false]` `[reject]` Intent: AD-20 bez zmian — stan pośredni.
  - `[medium]` `[patch]` Intent: sprawdzenie „test czyta” jest węższe niż „czyta” — interpolacja i `.mjs` poprawione; `tools/` i całe pliki jak w wierszach wyżej; ścieżek ze zmiennych reguła nie może widzieć (komentarz w kodzie).
  - `[false]` `[reject]` Intent: czysty klon bez testu — `## Verification` buduje paczkę w czystym klonie po pomiarze.
  - `[low]` `[reject]` Intent: `if` bramki i filtr sprawdzane jako tekst — GitHub nie biegnie w teście; to jest w „Ryzyka” planu.
  - `[false]` `[reject]` Intent: treść spoza intencji (kontrola ustawień, 3000 plików, DW-417) — plan i bilet ją zawierają.

### 2026-12-28 — Review pass (próba 2)
- verdicts: 27 findings — high 0, medium 5, low 19, false 3, maybe-false 0
- Diff dla soczewek: `git diff master...HEAD` bez pliku planu.
- findings:
  - `[medium]` `[defer]` Blind: przy ok. 138 min na bieg 1200 minut mieści ok. 8 biegów, a AD-33 zakłada 45–90 min bramki i liczył 13 biegów w grudniu — `DW-NEW-5.2-2`; krótszą bramkę robi backlog-67, tekst AD-33 należy do Winstona.
  - `[low]` `[patch]` Blind: AD-20 ma dalej stare wartości obok nowych — poprawione wartości („90 min”, „najwyżej 60”); reguły (`push: ['**']`, „najwyżej 30 min”, „do zbudowania”, „pomiar”) idą do Winstona pod `Open`; zgodę Program Leada na nową wartość daje scalenie.
  - `[low]` `[patch]` Blind: DW-526 i DW-410 nieaktualne — DW-526 zamknięty, DW-410 z linią Update; numer `DW-NEW-5.2-1` nadaje scalenie (reguła DW), więc zostaje.
  - `[low]` `[patch]` Blind: nic nie sprawdza odczytów kroków `tools/` pod pominiętymi ścieżkami — reguła `Filter` czyta teraz `tools/*.test.mjs` z wierszem testu; wcześniejsze uzasadnienie (pomiar w klonie bez plików) odpadło razem z pomiarem; self-testy PowerShell zostają poza regułą (napisane w `docs/release.md`).
  - `[low]` `[reject]` Blind: wyjątki `NotReads` obejmują całe pliki — carried (2026-12-27): to dane reguły i repo tymczasowe.
  - `[low]` `[reject]` Blind: `ci.yml` płaci dwa razy za jeden commit (`release/x.y` na commicie `master`) — carried dla grupy `ci-<sha>` (AD-20); szukanie zielonego biegu w `ci.yml` to nowa złożoność poza E05-REQ-08.
  - `[false]` `[reject]` Blind: instrukcja linii wydania każe czekać na bieg, którego nie będzie — linia `release/x.y` powstaje tylko, gdy coś czeka (krok 2), więc ma reverty w `src/` albo `web/`, a filtr je wybiera.
  - `[false]` `[reject]` Blind: skrypt nie czeka na trwający bieg i nie ponawia — E05-REQ-08 każe wtedy uruchomić bramkę; brak limitu `gh` to carried (2026-12-27).
  - `[low]` `[reject]` Blind: commit różniący się tylko pominiętymi plikami powtarza bramkę — intencja mówi o tym samym commicie.
  - `[low]` `[patch]` Blind: ryzyko czerwonej bramki na 2 rdzeniach nie jest zapisane — zdanie w `docs/release.md`.
  - `[low]` `[patch]` Blind: ręczna publikacja może przyjąć usuniętą gałąź — `git fetch --prune origin`.
  - `[low]` `[patch]` Blind: token zostaje w oknie po nieudanej publikacji — zdanie, aby usunąć zmienne także po błędzie.
  - `[low]` `[reject]` Edge: zawieszone `gh api` może zużyć minuty do limitu joba — carried (2026-12-27).
  - `[low]` `[patch]` Edge: stary lokalny ref gałęzi — jak wiersz Blind o `--prune`.
  - `[low]` `[patch]` Edge: paczka bez bramki może użyć starego `web/node_modules` — `npm ci` przed `package.ps1` w „Publish without the workflow”.
  - `[medium]` `[defer]` Edge: limit 115 min prawie równy czekaniu na mutex — carried (`DW-NEW-5.2-1`).
  - `[medium]` `[patch]` Edge: reguła widzi tylko literały — carried (2026-12-27): ścieżek ze zmiennych reguła nie może widzieć, komentarz w kodzie to mówi.
  - `[false]` `[reject]` Edge: czytelnik może wziąć limity za zmierzone — `docs/release.md` mówi „estimate, not a measurement”, a plan zapisuje niespełnione kryterium.
  - `[low]` `[reject]` Edge: `## Implementation Notes` bez obliczenia — dotyczy tylko pliku planu; obliczenie wpisuje ta próba przed finalizacją.
  - `[low]` `[patch]` Verification: reguła `Filter` nie czyta testów w `tools/` — jak wiersz Blind o `tools/`.
  - `[low]` `[reject]` Verification: krok artefaktu dodaje drugi błąd, gdy bramka jest pominięta, a paczka pada — rzadkie, sam komunikat; poprawka zmienia listę dozwolonych kluczy kroku (AD-20).
  - `[low]` `[patch]` Verification: AD-20 ma dalej stare wartości — jak wiersz Blind o AD-20.
  - `[low]` `[patch]` Intent: reguła `Filter` węższa niż „test czyta” — jak wiersz Blind o `tools/`.
  - `[low]` `[patch]` Intent: tabela nie pokazuje czasów wejściowych ani logów ALDER — `docs/release.md` mówi, że czas w tabeli to 2 razy najdłuższy czas, który bieg go dał, i wymienia bramki scalenia.
  - `[medium]` `[defer]` Intent: bramka lokalna ma nowe, dłuższe limity — carried (`DW-NEW-5.2-1`).
  - `[low]` `[patch]` Intent: AD-20 nie zgadza się sam ze sobą — jak wiersz Blind o AD-20.
  - `[medium]` `[defer]` Intent: żaden test nie pokazuje, że CI mieści się w puli — jak wiersz Blind o liczbie biegów (`DW-NEW-5.2-2`).

## Independent review

Etap przeglądu, 2026-12-28 (auto), `bmad-review`, ran on ALDER (B760 Pro RS/D4). Przegląd czytał `git diff 687ae71f 2e6aff94` bez pliku planu; plan i commity dostała tylko soczewka `edge-case-hunter`. Soczewki: `adversarial` (17), `edge-case-hunter` (11), `verification-gap` (3). `structure` i `prose` dotyczą tylko dokumentów, więc nie biegły.

**Triage:** 31 znalezisk: 21 `patch`, 4 `defer`, 6 `reject`. Waga: high 0, medium 4, low 27.

- `[medium]` `[patch]` Adversarial, Edge, Verification (3 wiersze): reguła `Filter` milczy, gdy test podaje ścieżkę, której repo nie ma (dziś całe `docs/user`) — taka ścieżka liczy się teraz jako najbliższy istniejący folder albo sam pominięty folder; nowe wiersze testu.
- `[low]` `[patch]` Edge: nazwa ucięta przed zmienną (`"_bmad-output/backlog/story-" + name`) znika bez śladu — ta sama poprawka i wiersz testu.
- `[low]` `[patch]` Verification: test, który przechodzi folder `docs`, czyta też `docs/user` — reguła zgłasza też folder, który zawiera pominięty folder; wiersz testu.
- `[low]` `[patch]` Adversarial, Edge (2 wiersze): reguła nie czyta innych skryptów Node w `tools/` — czyta teraz wszystkie pliki `.mjs` z `tools/`. Pliki `.csproj`, `.props` i `.json` zostają poza regułą: dziś żaden nie podaje pominiętej ścieżki.
- `[low]` `[patch]` Edge: plan (Code Map) mówi, że `tools/osk-overlay-probe/run.mjs` nie biegnie w bramce — `node --test` uruchamia go do pierwszego procesu; folderu `probes` wtedy nie czyta. Plik jest teraz pod regułą, z wyjątkiem i powodem.
- `[low]` `[patch]` Adversarial (2 wiersze), Edge: czas `selftests` to dolna granica, a zapas „4 razy” i „138 min” tego nie mówią — zdania w `docs/release.md`. Limity bez zmian: 58 self-testów trwało 1534,7 s, więc 125 min to nadal ponad 3 razy czas z biegu 52231283453.
- `[low]` `[patch]` Adversarial: `git push --atomic` gałęzi i tagu uruchamia bramkę dwa razy — zdanie w `docs/release.md`.
- `[low]` `[patch]` Adversarial: krok 4 dnia wydania każe czekać na bieg, którego może nie być — zdanie w `docs/release.md`.
- `[low]` `[patch]` Adversarial: token zostaje w oknie po błędzie publikacji — polecenie ma `try`/`finally`.
- `[low]` `[patch]` Adversarial, Edge (2 wiersze): AD-20 podaje „tabelę w tym pliku” i starą regułę 30 min jako dzisiejszą — poprawione miejsce tabeli, stara reguła ma „Przed ticketem 5.2”.
- `[low]` `[patch]` Adversarial: kod nazywa szacunek pomiarem — `TableTimes` w `RunGatesScriptTests` i komentarz w `CiWorkflowTests`.
- `[low]` `[patch]` Adversarial, Edge (3 wiersze): stary wyzwalacz w opisie `ReleaseWorkflowTests` i stary limit 90 min w `tools/adr-release-tests-in-default-configuration.md` — poprawione.
- `[low]` `[patch]` Edge: `DW-NEW-5.2-1` cytuje „60 min or more”, a instrukcje mówią „90 min or more” — poprawione we wpisie i w `deferred`.
- `[low]` `[defer]` Adversarial: zmiana tylko w `.agents/**`, `_bmad/**` albo `AGENTS.md` uruchamia pełny bieg — filtr narzuca E05-REQ-07; szerszy filtr jest drugą drogą naprawy w `DW-NEW-5.2-2`.
- `[medium]` `[defer]` Adversarial: liczby AD-33 (45–90 min, 35–65 % puli) nie zgadzają się z szacunkiem — `DW-NEW-5.2-2`; tekst AD-33 należy do Winstona.
- `[low]` `[defer]` Adversarial: AD-20 ma stary wyzwalacz i „do zbudowania” — plan zabrania zmiany reguł w AD-20; pod `Open` do Winstona.
- `[low]` `[defer]` Edge: `_bmad/custom/fp-lead-core.toml:55` mówi o limicie joba 90 min — plik należy do Process Leada; pod `Open`.
- `[low]` `[reject]` Adversarial: trwający bieg `ci.yml` liczy się jak brak biegu — tak mówi E05-REQ-08; log podaje numer i stan biegu, a `docs/release.md` każe czekać.
- `[low]` `[reject]` Adversarial: zielony bieg `release.yml` tego samego commita się nie liczy — E05-REQ-08 mówi o biegu `ci.yml`; po czekaniu na zielony `ci.yml` żaden z obu tagów nie powtarza bramki.
- `[low]` `[reject]` Adversarial: `master` i `release/x.y` na jednym commicie dzielą grupę `concurrency` — grupę narzuca AD-20; bieg tego commita i tak powstaje, a linia z revertami ma własny commit.
- `[low]` `[reject]` Adversarial: dwa całe pliki w `NotReads` — to dane reguły i repo tymczasowe; lista ścieżek dodaje utrzymanie bez dzisiejszej szkody.
- `[low]` `[reject]` Edge: `gh api` może zawisnąć — rzadkie; bieg wydania obserwuje osoba, która może go anulować, a job ma limit. Własny limit czasu dodaje proces do zabicia.
- `[low]` `[reject]` Verification: self-testy PowerShell są poza regułą — `docs/release.md` to mówi, a dziś żaden z bramki nie czyta pominiętych plików (sprawdzone w `tools/`); potrzebny byłby parser PowerShell.

**Dane sprawdzone przez przegląd** (na GitHubie tylko odczyt):
- Tabela w `docs/release.md`: każdy z 24 czasów to 2 razy najdłuższy czas z biegów `ci.yml` 49750872416, 51779111288, 51861799793, 52159626217 i 52231283453. Biegi `release.yml` 51785812459 i 51950868552 nie mają dłuższego kroku.
- `tools/find-green-ci-run.ps1` z prawdziwym `gh api`: commity `dd67299a`, `e3d56852` i `105f5993` dały `run=<id>`, a `be7bc8c1` (czerwony bieg) dał brak wyjścia i „the gate runs”; kod 0 za każdym razem. Zapytanie działa więc na prawdziwych danych. Uprawnienie `actions: read` tokena workflowu, filtr ścieżek i `concurrency` dalej nie biegły na GitHubie.

**Weryfikacja przeglądu** (pod mutexem bramki, ran on ALDER):
- Bieg 1 na `89e761bf` (`%TEMP%\mediastation-briefs\5.2-review-test-1.log`): `dotnet test --filter "Category!=Desktop"` dał kod 2, 17 czerwonych z 8279, wszystkie w `CiWorkflowTests`. Przyczyna: dwa fałszywe zgłoszenia nowej reguły (zdanie, które zaczyna się od `docs/release.md`, i połączona lista danych testu). Poprawka: `8af523db`.
- Ten sam bieg: `tools/run-gates.ps1 -SelfTest` w 5.1 i w 7 `SELFTEST PASS (55 cases)`, kod 0; `tools/cut-release.ps1 -SelfTest` w 5.1 i w 7 `SELFTEST PASS`, kod 0. Oba skrypty nie zmieniły się potem.
- Scalenie `master` `197dde1e` (z 2.13) do gałęzi na polecenie Ticket Leada: `5399c491`. Jeden konflikt w `deferred-work.md`; zostały obie strony.
- Bieg 2 na `5399c491` (`5.2-review-test-2.log`): `CiWorkflowTests` 98 z 98; `dotnet test --filter "Category!=Desktop"` 8279 testów, 0 czerwonych, 0 pominiętych, kod 0.
- Testy `web/` i `node --test` nie biegły w przeglądzie: gałąź nie zmienia `web/` ani żadnego pliku `.mjs`. Na scalonym drzewie daje je bramka scalenia.
- `tools/package.ps1` w czystym klonie: nie powtórzone; przegląd nie zmienia paczki.
- Pełna bramka: nie biegła (reguła z 2026-12-28). Live: not-applicable, live checks off.

## Auto Run Result

Status: built

Etap dev, próba 2, 2026-12-28, ran on ALDER (płyta B760 Pro RS/D4), baza `d999f6cc`.

**Zmiana:** `ci.yml` biegnie na push `master` i `release/**` i na pull request, z filtrem ścieżek i `concurrency`. `release.yml` pomija bramkę tylko po zielonym biegu `ci.yml` tego samego commita. Limity kroków i jobów wynikają z obliczenia w `docs/release.md`; to szacunek, nie pomiar. `timeout-minutes` obu workflowów: 290. Największy limit kroku: 125 min (`selftests`).

**Pliki:**
- `.github/workflows/ci.yml` -- wyzwalacze, filtr, `concurrency`, `timeout-minutes: 290`.
- `.github/workflows/release.yml` -- `actions: read`, krok `ci`, `if` bramki, `timeout-minutes: 290`.
- `tools/find-green-ci-run.ps1` -- nowy skrypt: szuka zielonego biegu `ci.yml`.
- `tools/run-gates.ps1` -- tylko limity, domyślny `-StepTimeoutMinutes` i ich opisy.
- `tools/cut-release.ps1` -- z pomocy usunięty czas bramki.
- `docs/release.md` -- nowe CI, obliczenie czasu na 2 rdzeniach, publikacja bez workflowu.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs`, `ReleaseWorkflowTests.cs`, `RunGatesScriptTests.cs`, `FindGreenCiRunScriptTests.cs` (nowy).
- `architecture-mediastation.md` (AD-20, tylko wartości), `deferred-work.md`, ten plan.

**Przegląd** (próba 2: 27 wierszy; high 0, medium 5, low 19, false 3):
- Naprawione w próbie 2: 13 wierszy `low` (wartości w AD-20; DW-526 i DW-410; reguła `Filter` czyta `tools/*.test.mjs`; tabela i logi w `docs/release.md`; ryzyko czerwonej bramki na 2 rdzeniach; `git fetch --prune`, `npm ci` i usunięcie tokenu w publikacji bez workflowu). Nowych poprawek `medium` nie ma.
- Odłożone: DW-NEW-5.2-1 (zawieszony krok trzyma mutex bramki dłużej), DW-NEW-5.2-2 (ok. 8 pełnych biegów w 1200 minutach).
- Odrzucone: powody przy każdym wierszu `[reject]` w logu.
- `followup_review_recommended: true`: filtr ścieżek, grupa `concurrency` i zapytanie o bieg nigdy nie biegną na GitHubie w teście. Liczby poprawek próby 1: high 0, medium 1.

**Weryfikacja** (testy pod mutexem bramki):
- `dotnet test --filter "Category!=Desktop"`: 8274 testy, 0 czerwonych, 0 pominiętych, kod 0, na `5724799f` (`%TEMP%\mediastation-briefs\5.2-dev-2-test-3.log`). Wcześniej na `a62c435c`: 8273, 0 czerwonych, kod 0 (`5.2-dev-2-test-1.log`).
- `tools/run-gates.ps1 -SelfTest` w 5.1 i w 7 na `5724799f`: `SELFTEST PASS (55 cases)`, kod 0 (ten sam log `test-3`).
- `tools/cut-release.ps1 -SelfTest` w 5.1 i w 7 na `a62c435c`: `SELFTEST PASS`, kod 0 (`test-1`). Skrypt nie zmienił się potem.
- `5.2-dev-2-test-2.log` jest pusty: bieg zatrzymany w kolejce na mutex, bo limity się zmieniły.
- Żaden test nie był czerwony.
- `git diff 23c9a7e1 HEAD -- tools/run-gates.ps1`: tylko limity, domyślny parametr i opisy.
- `tools/package.ps1` w świeżym klonie: kod 0 w próbie 1 (`5c5743a6`); próba 2 nie zmienia paczki.
- Pełna bramka: nie biegła w próbie 2 (reguła z 2026-12-28); daje ją scalenie biletu.
- Live: not-applicable, live checks off.

**Ryzyka i braki:**
- E05-REQ-09: czas na 2 rdzeniach to obliczenie, nie pomiar. Pierwszy bieg `ci.yml` w prywatnym repo daje prawdziwe czasy. Ta pozycja akceptacji jest otwarta, nie spełniona.
- `selftests` 1801 s to dolna granica. Współczynnik 2 nie liczy mniejszej pamięci runnera.
- `timeout-minutes: 290` czeka na zgodę Program Leada przed scaleniem (AD-20).
- Reguły w AD-20 i założenie 45–90 min w AD-33 są nieaktualne (Winston).
- `master` przesunął się po scaleniu `a62c435c` (`61bf92ff`, w tym backlog-65). `git merge-tree` pokazuje jeden konflikt: `deferred-work.md`. Testy nie biegły na tym `master`.
- GitHub nie biegnie w żadnym teście.

## Earlier dev attempt 1

Status: in-progress

Etap dev, 2026-12-27, ran on ALDER (płyta B760 Pro RS/D4), baza `c3a04610`. Praca stoi przed pomiarem bramki na 2 rdzeniach: czeka na zgodę Epic Leada (decyzja Initiative Leada, 2026-12-27 (auto)). Wszystko inne jest gotowe i zacommitowane.

**Zmiana:** `ci.yml` biegnie na push `master` i `release/**` i na pull request, z filtrem ścieżek i `concurrency`. `release.yml` pomija bramkę tylko po zielonym biegu `ci.yml` tego samego commita. Limity kroków i jobów wynikają z tabeli w `docs/release.md`; tabela ma dziś szacunki.

**Pliki:**
- `.github/workflows/ci.yml` -- wyzwalacze, filtr, `concurrency`, `timeout-minutes: 350`.
- `.github/workflows/release.yml` -- `actions: read`, krok `ci`, `if` bramki, `timeout-minutes: 350`.
- `tools/find-green-ci-run.ps1` -- nowy skrypt: szuka zielonego biegu `ci.yml`.
- `tools/run-gates.ps1` -- tylko limity, domyślny `-StepTimeoutMinutes` i ich opisy.
- `tools/cut-release.ps1` -- z pomocy usunięty czas bramki (poprawka z przeglądu, poza listą zadań).
- `docs/release.md` -- nowe CI, czas bramki na 2 rdzeniach, publikacja bez workflowu.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs`, `ReleaseWorkflowTests.cs`, `RunGatesScriptTests.cs`, `FindGreenCiRunScriptTests.cs` (nowy).
- `deferred-work.md` -- DW-417 zamknięty, nowy DW-NEW-5.2-1.

**Przegląd** (34 wiersze w `## Review Triage Log`; high 0):
- Naprawione: ścieżki z prefiksem albo interpolacją w regule `Filter` (jedyny wpis `medium`); `.mjs`, `.mts`, `.js` w regule; glob i `{name}` w ścieżce; `docs/release.md`: commit bez biegu, `--event push`, zablokowane minuty, stary lokalny tag, warunek stopu i stare `artifacts`; czas bramki w `cut-release.ps1`.
- Czeka na pomiar: liczba biegów na miesiąc w `docs/release.md`.
- Odłożone: DW-NEW-5.2-1 (zawieszony krok trzyma mutex bramki dłużej).
- Odrzucone: powody przy każdym wierszu `[reject]` w logu.
- `followup_review_recommended: true`: filtr ścieżek, grupa `concurrency` i zapytanie o bieg nigdy nie biegną na GitHubie w teście. Liczby poprawek: high 0, medium 1.

**Weryfikacja:**
- Testy z filtrem z `## Verification` pod mutexem: 286/0 (`%TEMP%\mediastation-briefs\5.2-dev-test-2.log`, treść `e9a8bf7c`) i 291/0 po poprawkach (`5.2-dev-test-3.log`, treść `5c5743a6`), kod 0. Żaden test nie był czerwony.
- `run-gates.ps1 -SelfTest` w 5.1 i w 7 na `15ed48e4`: `SELFTEST PASS (55 cases)`, kod 0.
- `tools/package.ps1` w świeżym klonie `5c5743a6`: kod 0.
- `git diff 23c9a7e1 -- tools/run-gates.ps1`: tylko limity, domyślny parametr i opisy.
- Pełna bramka `-Ref ticket-5.2` na `15ed48e4`: `GATE PASS`, kod 0, `DOTNET passed=7984 failed=0 skipped=0 desktopExcluded=110` (`%TEMP%\mediastation-briefs\5.2-dev-gate.log`). Suma kroków na wszystkich rdzeniach: 2686 s, w tym `selftests` 1287 s, `npm-test-edge` 400 s, `dotnet-test` 209 s. To nie jest pomiar na 2 rdzeniach.
- Live: not-applicable, live checks off.

**Ryzyka i braki:**
- E05-REQ-09 nie jest spełnione: nie ma pomiaru, limity są z szacunków.
- AD-20 ma stare wartości limitów (90 min, 30 min); wpisuje je krok po pomiarze.
- Zadania otwarte: pomiar, zastąpienie szacunków, AD-20.
- GitHub nie biegnie w żadnym teście.

## Design Notes

**`ci.yml`.** Kolejność wzorców ma znaczenie: późniejszy wzorzec dodatni przywraca plik po negacji (dokumentacja GitHub, odczyt 2026-12-27). Lista `paths` jest taka sama w `push` i w `pull_request`:

```yaml
on:
  push:
    branches: [master, 'release/**']
    paths:
      - '**'
      - '!_bmad-output/**'
      - '!docs/user/**'
      - '_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md'
concurrency:
  group: ci-${{ github.event_name == 'pull_request' && github.ref || github.sha }}
  cancel-in-progress: true
```

GitHub patrzy na pierwsze 3000 zmienionych plików. Gdy większy push nie uruchomi `ci.yml`, wydanie uruchamia bramkę.

**Reguła `Filter`.** Mała funkcja w teście stosuje filtr z pliku: ostatni pasujący wzorzec decyduje. Zna tylko formy `**`, `<folder>/**` i pełną ścieżkę, a inną formę zgłasza jako problem. Druga funkcja szuka w tekstach `tests/**/*.cs` i `web/**/*.{ts,tsx}` (bez `node_modules` i `dist`) literałów pod każdym folderem, który filtr neguje (dziś `_bmad-output` i `docs/user`; w kopii z `!docs/**` także `docs`):
- C#: kolejne literały od nazwy folderu, złączone znakiem `/`, oraz jeden literał ze ścieżką;
- TypeScript: literał ze ścieżką, bez `../` z przodu i bez `?raw` z tyłu.

Odwołanie do istniejącego pliku, którego filtr nie wybiera, to problem. Odwołanie do istniejącego folderu pod negacją też. Odwołanie, które nie jest odczytem, stoi na zamkniętej liście wyjątków z powodem: folder w `web/vitest.config.ts` oraz całe pliki `PublishReleaseScriptTests.cs` (repo tymczasowe) i `CiWorkflowTests.cs` (dane samej reguły). Wyjątek bez odwołania też jest problemem. Test wymaga, żeby funkcja znalazła znane odczyty `DESIGN.md` w C# i w TypeScript. Usunięcie pominiętych plików przed pomiarem sprawdza też odczyty, których tekst nie pokazuje.

**`release.yml`.**

```yaml
      - name: Look for a green gate of this commit
        id: ci
        env:
          GH_TOKEN: ${{ github.token }}
        run: |
          ./tools/find-green-ci-run.ps1
          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

      - name: Run the gate
        if: steps.ci.outputs.run == ''
```

`permissions` dostaje `actions: read`, bo uprawnienie spoza listy ma wartość `none`, a prywatne repo wymaga prawa odczytu.

**`tools/find-green-ci-run.ps1`** (PowerShell 7, bez parametrów; czyta `GITHUB_REPOSITORY` i `GITHUB_OUTPUT`):
1. SHA daje `git rev-parse HEAD`, czyli commit, z którego powstaje paczka. Działa też dla tagu z opisem.
2. Zapytanie: `gh api "repos/<repo>/actions/workflows/ci.yml/runs?head_sha=<sha>&event=push&per_page=100"`.
3. Skrypt sam sprawdza każdy bieg: `head_sha`, `event = push`, `path` zaczyna się od `.github/workflows/ci.yml`, `status = completed`, `conclusion = success`, `id` to liczba.
4. Zielony bieg: dopisuje `run=<id>` do `GITHUB_OUTPUT` i wypisuje `id`, `run_number` i `html_url`.
5. Każdy inny wynik, także wyjątek: wypisuje powód i zdanie, że bramka biegnie, nie pisze wyjścia i kończy kodem 0.

**Wzory limitów** (`t` to czas z pomiaru w sekundach, `M` to suma kroków):
- krok: `2 × t`, zaokrąglone w górę do pełnych 5 minut, co najmniej 5 minut. Czysty check bierze wolniejszą edycję;
- `-StepTimeoutMinutes`: największy limit kroku;
- job (ta sama wartość w obu workflowach): `2 × M + 15 min`, zaokrąglone w górę do pełnych 10 minut. 15 minut to przygotowanie, paczka i publikacja.

Sprawdź też: `-StepTimeoutMinutes` najwyżej limit joba minus 30 (AD-20) i limit joba najwyżej 360 minut (granica GitHuba). Gdy wzór daje więcej niż 360, zatrzymaj się ze statusem `blocked`.

**Tabela w `docs/release.md`:** `| Step | Time on two cores (s) | Limit (min) |`, jeden wiersz na krok z raportu bramki (24 wiersze, nazwy jak w raporcie, limit także przy obu edycjach), potem wiersz sumy z limitem joba. Obok stoją: data, commit, maszyna, rdzenie, wzory i szacunek minut na bieg.

**Pomiar:** zastąpiony obliczeniem 2026-12-28 (`## Plan Change Log`). Kroki niżej nie biegną.
1. Zacznij, gdy kod, testy i dokumentacja są zacommitowane. Pomiar trzyma mutex bramki prawdopodobnie 90–120 minut, a inne sesje mają pierwszeństwo i czekają na mutex najwyżej 120 minut. Zacznij więc wtedy, gdy żaden inny proces `run-gates.ps1` nie biegnie ani nie czeka. Gdy po 3 godzinach nie ma takiej chwili, stań w kolejce mutexu.
2. Zrób czysty klon gałęzi w `%TEMP%\ms-5.2`. Usuń w nim wszystkie pliki, które filtr pomija, i zacommituj to tylko w klonie. Gałąź ma w tym momencie szacunki (sekundy): `dotnet-test` 900, `npm-test-edge` 1050, `selftests` 3600, `check-checks-module` 600 na edycję, `check-watch-keys-prompt` 300 na edycję, każdy z pozostałych 17 kroków 150. Wzory dają z nich limity 30, 35, 120, 20, 10 i 5 minut, a dla joba 350 minut. Szacunki nie mogą zostać w kodzie końcowym.
3. Uruchom w osobnym, odłączonym procesie `pwsh` w klonie. Zapisz log i plik `.done` w `%TEMP%\mediastation-briefs\` i czekaj na nie w tej samej turze. Narzędzia sesji mają limit 2 godzin na proces w tle, więc zwykłe tło nie wystarcza.

   ```powershell
   $p = [Diagnostics.Process]::GetCurrentProcess(); $p.ProcessorAffinity = 0x30000
   $env:MSBUILDDISABLENODEREUSE = '1'; $env:UseSharedCompilation = 'false'
   Remove-Item Env:NO_COLOR, Env:__COMPAT_LAYER -ErrorAction SilentlyContinue
   ./tools/run-gates.ps1 -Ref two-cores -MutexWaitMinutes 600
   ```

4. W czasie biegu odczytaj raz `ProcessorAffinity` procesów potomnych (`dotnet`, `node`, `powershell`) i zapisz wynik.
5. Po `GATE PASS` zapisz cały raport w planie. Potem w klonie zrób `git clean -xdf` i zbuduj paczkę (`## Verification`). Na końcu usuń klon.

Gdy test jest czerwony, bo brakuje pominiętego pliku, dodaj ten plik do filtra i zmierz jeszcze raz. Gdy test jest czerwony tylko od wolnych rdzeni, dopisz wpis DW i uruchom pomiar jeszcze raz. Druga czerwień daje status `blocked` z listą testów i czasami kroków: `ci.yml` w prywatnym repo też byłby wtedy czerwony.

**Decyzje (2026-12-27 (auto), Plan 5.2, ran on ALDER):**
- Dwa rdzenie to dwa rdzenie E, procesory logiczne 16 i 17 (maska `0x30000`). Powód: prosta pętla trwa na nich ok. 1,7 razy dłużej niż na rdzeniu P (707–772 ms i 424 ms), a runner GitHuba też jest wolniejszy od rdzenia P. Procesy potomne dziedziczą maskę; `pwsh` i Node widzą 2 procesory.
- Zapas to 2 razy zmierzony czas. To dotychczasowa reguła kroków z AD-20 („ok. 2 razy”).
- Jeden zielony bieg `push` wystarcza, także obok czerwonego biegu tego samego commita. Tak mówi E05-REQ-08.
- Zapytanie jest w skrypcie, nie w YAML, bo test musi je uruchomić, a tekst `gh` w krokach pilnuje reguły publikacji.
- Tabela w dokumentacji jest źródłem dla testów, więc liczby w czterech plikach nie mogą się rozjechać.

**„Publish without the workflow”** (`docs/release.md`, po angielsku). Kolejność:
1. Sprawdź ustawienia: `gh variable list`, `gh secret list` i widoczność `RELEASES_REPO`. Ta kontrola jest też w opisie zwykłego tagu, bo workflow pokazuje błąd ustawień dopiero po bramce.
2. Sprawdź, że tag jest na `origin` (`git ls-remote --exit-code origin refs/tags/v1.2.3`) i że jego commit jest na `origin/master` albo na `origin/release/*`. Skrypt nie sprawdza tagu w prywatnym repo z kodem.
3. Anuluj bieg workflowu, który czeka na minuty. Bieg, który ruszy później, znajdzie wydanie i niczego nie nadpisze.
4. Przełącz czyste drzewo na tag. Uruchom bramkę, chyba że ten commit ma `GATE PASS`.
5. `tools/package.ps1 -Version 1.2.3 -OutDir artifacts`, potem `tools/check-release-package.ps1 -SelfTest` i z `-Version`, `-Zip`, `-Manual`.
6. Ustaw `RELEASES_REPO` i `RELEASES_TOKEN` w tym oknie. GitHub nie pokazuje zapisanego sekretu, więc użytkownik bierze token ze swojego magazynu haseł albo tworzy nowy. `GH_TOKEN` zostaje pusty: skrypt używa wtedy loginu `gh`.
7. `./tools/publish-release.ps1 -Version 1.2.3 -CodeRepo <owner/name> -AssetsDir artifacts`, potem usuń obie zmienne.

**Ryzyka:** GitHub nie biegnie w żadnym teście; filtr, grupę i zapytanie sprawdza dopiero użytkownik (kroki 8 i 10 z AD-33). Pomiar nie odtwarza 8 GB pamięci ani dysku runnera. Bieg może trwać dłużej niż 45–90 minut z AD-33; wtedy pod `Open` podaj, ile biegów mieści się w 1200 minutach. Wyższy limit `selftests` znaczy też, że zawieszony krok trzyma lokalną bramkę dłużej; podaj to pod `Open`.

## Verification

**Commands:** (PowerShell, root worktree; każdy pełny bieg testów zapisz do logu, który podaje brief)
Od próby 2 (2026-12-28) w etapie dev biegną tylko testy zmienionych ścieżek (`_bmad/custom/bmad-build-auto.toml`), pod mutexem bramki. Pełną bramkę daje scalenie biletu.
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0, zero czerwonych
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (55 cases)` w obu
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/cut-release.ps1 -SelfTest` i `pwsh -NoProfile -File tools/cut-release.ps1 -SelfTest` -- expected: kod 0 w obu
- `pwsh -NoProfile -File tools/package.ps1 -Version 0.0.0-test.52 -OutDir $env:TEMP\ms-pkg-5.2` w czystym klonie -- wykonane w próbie 1 (`5c5743a6`); paczka nie zależy od zmian próby 2
- `git diff 23c9a7e1539fc675b259679d615b6f6bb08f8bfe HEAD -- tools/run-gates.ps1` po scaleniu `master` -- expected: poza zmianami z `master` tylko `LimitMinutes`, domyślny `-StepTimeoutMinutes` i ich opisy
- `git diff master...HEAD --stat` -- expected: tylko pliki biletu, bez całych plików zmienionych przez końce linii
- Pełna bramka: bramka scalenia biletu (Epic Lead), nie etap dev.

**Live (not-applicable: live checks off):**
- Brak pozycji: bilet nie zmienia aplikacji ani żadnego `tools/check-*`.

**Manual checks (if no CLI):**
- Porównaj każde polecenie z „Publish without the workflow” z parametrami skryptów -- expected: te same nazwy parametrów i zmiennych.
- Zielony bieg `ci.yml` na GitHubie sprawdza użytkownik w kroku 8 epiki. To nie jest warunek zakończenia biletu.
