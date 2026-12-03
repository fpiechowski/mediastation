---
title: '.github/workflows/ci.yml: bramka przy każdym pushu i PR'
type: chore
ticket: '8'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: 'bfda4eb87b7b38dd363f90134055de53c7b0a2c9'
route: full
route_source: pinned
risk: medium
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

**Problem:** Push i PR nie dostają dziś żadnego werdyktu testów: jedyny workflow to `release.yml` na tagu `v*` (R7, Done when 3 epiki). Bramka L0–L4 (`tools/run-gates.ps1`, tickety 2.4–2.6) działa tylko lokalnie.

**Approach:** Nowy `.github/workflows/ci.yml` według AD-20 i ADR-B (AD-18): jeden job na `windows-latest`, który ustawia .NET i Node, wypisuje wersję Edge z obrazu i woła `./tools/run-gates.ps1` w `pwsh`. Nowa klasa `CiWorkflowTests` w `MediaStation.Core.Tests` sprawdza statycznie każdą regułę AD-20 na pliku i na zepsutych kopiach w pamięci.

## Boundaries & Constraints

**Always:**
- Wyzwalacze tylko `push` z `branches: ['**']` (bez `tags`, `tags-ignore`, `branches-ignore`, `paths`) i `pull_request` bez filtrów.
- `permissions: contents: read` na poziomie workflow; job nie ma własnego `permissions`.
- Akcje tylko `actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, każda w tej samej wersji (`@vN`) co w `release.yml`.
- Kroki w tej kolejności: checkout; setup .NET (`global-json-file: global.json`); setup Node (`node-version: '24'`, `cache: npm`, `cache-dependency-path: web/package-lock.json`); wersja Edge; bramka jako ostatni krok.
- Setup Node stoi przed bramką: krok `dotnet-test` bramki buduje App, a cel `BuildWeb` (`src/MediaStation.App/MediaStation.App.csproj:87-116`) woła `npm ci` i `npm run build:page`.
- Krok Edge czyta wersję pliku `msedge.exe` (`(Get-Item …).VersionInfo.ProductVersion`, najpierw `${env:ProgramFiles(x86)}`, potem `$env:ProgramFiles`) i jej nie uruchamia. Brak pliku: komunikat i `exit 1` (AD-19: brak `msedge.exe` to FAIL).
- Krok bramki: `./tools/run-gates.ps1 -Ref ci`, potem `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }`. Bez `-StepTimeoutMinutes` i innych parametrów: ten sam zestaw co lokalnie (AD-20).
- `defaults.run.shell: pwsh` na jobie (jak `release.yml`); `timeout-minutes: 60` na jobie (bramka trwa ok. 15 min na ALDER, runner jest wolniejszy).
- Żaden `run:` nie ma `${{`. Komentarze w `ci.yml` po angielsku (STE) i bez słów `schedule`, `secrets.`, `upload-artifact`, bo sprawdzenie Verify (2) to `grep` całego pliku.
- Każda reguła testu to funkcja na tekście workflow, która zwraca listę problemów; ta sama funkcja sprawdza plik i zepsute kopie.

**Never:**
- Zmiany w `release.yml`, `ReleaseWorkflowTests`, `docs/release.md` (ticket 2.9), w `tools/run-gates.ps1` (bramka jest gotowa), w `_bmad/custom/fp-lead-core.toml` i `AGENTS.md`.
- `schedule`, `workflow_dispatch`, sekrety, `env` z sekretem, artefakty (`upload-artifact`), `concurrency`, macierz, drugi job, self-hosted runner, krok z kontem, start Edge (także `--headless`).
- Push, tag, ręczny bieg na GitHubie: bieg workflow sprawdza użytkownik w odbiorze (Decision 2026-12-02 (auto), Sofia).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Plik zgodny | `ci.yml` z repo | każda reguła: zero problemów | No error expected |
| Sekret | kopia z `env: { TOKEN: ${{ secrets.X }} }` na poziomie workflow | reguła zakazanego tekstu zgłasza `secrets.` | test oczekuje problemu |
| `schedule` | kopia z `schedule: [{ cron: '0 3 * * *' }]` pod `on` | reguły wyzwalaczy i zakazanego tekstu zgłaszają `schedule` | test oczekuje problemu |
| Obca akcja | `actions/setup-node@…` zmienione na `someone/setup-node@…` | reguła akcji zgłasza akcję spoza listy | test oczekuje problemu |
| Inna wersja akcji | `actions/checkout@v7` zmienione na `@v6` | reguła akcji zgłasza różnicę z `release.yml` | test oczekuje problemu |
| Tagi w push | kopia z `tags: ['v*']` pod `push` | reguła wyzwalaczy zgłasza `tags` | test oczekuje problemu |
| Zapis | `contents: read` → `contents: write` | reguła uprawnień zgłasza problem | test oczekuje problemu |
| Artefakt | dodany krok `uses: actions/upload-artifact@v4` | reguły akcji i zakazanego tekstu zgłaszają problem | test oczekuje problemu |
| Inny runner | `windows-latest` → `ubuntu-latest` | reguła runnera zgłasza problem | test oczekuje problemu |
| Brak bramki | krok bramki usunięty | reguła kroków zgłasza brak `./tools/run-gates.ps1` | test oczekuje problemu |

Każda mutacja sprawdza, że kopia różni się od oryginału (mutacja, która nic nie zmieniła, to FAIL testu).

</intent-contract>

## Code Map

- `.github/workflows/release.yml` -- wzór układu (`defaults.run.shell: pwsh`, `timeout-minutes`, kroki setup) i źródło wersji akcji (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`). Tylko do odczytu.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- wzór testu: `YamlStream`, klucz `on` jako tekst, `Get`, `Keys`, `Scalar`, `Steps`, `Run`, `FindRepoRoot` (szukanie `MediaStation.slnx`). Kopiuj pomocniki jako prywatne metody nowej klasy (tak robią `RunGatesScriptTests` i `CheckInventoryTests`); nie zmieniaj tej klasy.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- ma już `YamlDotNet` 18.1.0; bez zmian.
- `tools/run-gates.ps1` -- wywoływany skrypt; `exit $gateExit` (0 = `GATE PASS`); `-Ref` nazywa folder logów `%TEMP%\mediastation-briefs\<Ref>-gate\`. Tylko do odczytu.
- `global.json` -- SDK `10.0.402`, runner testów Microsoft.Testing.Platform.
- Zależności bramki na czystym runnerze (przegląd kodu, plan 2.8): node w PATH (`tools/run-all-check-selftests.ps1:182`, DW-217 w `run-gates.ps1:423-426`), oba hosty PowerShell (są w obrazie), bez `%LOCALAPPDATA%\MediaStation`, `apps.json` i `Global\`. Nie znaleziono blokera.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- nowa klasa (bez cechy `Desktop`): funkcje reguł na tekście (wyzwalacze, runner i job, uprawnienia, zakazany tekst, akcje i wersje z `release.yml`, kroki i ich kolejność, powłoka `pwsh` kroku bramki, brak `${{` w `run`, `timeout-minutes` od 30 do 120), `[Fact]` na pliku dla każdej reguły i `[Theory]` na każdym wierszu macierzy I/O -- napisz najpierw, czerwona bez pliku.
- [ ] `.github/workflows/ci.yml` -- nowy workflow według Always; nagłówek z komentarzem (ticket 2.8, AD-20: co robi, że bez konta i bez sekretów, że publikację robi `release.yml`).

**Acceptance Criteria:**
- Given repo z `ci.yml`, when biegnie `dotnet test --filter "Category!=Desktop"` (krok `dotnet-test` bramki), then wszystkie testy `CiWorkflowTests` są w TRX jako `Passed`, w tym przypadki z zepsutymi kopiami (sekret, `schedule`, obca akcja).
- Given `ci.yml`, when biegnie `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml`, then nie ma trafień (exit 1).
- Given drzewo z tym ticketem, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.8`, then ostatnia linia to `GATE PASS`, exit 0, `skipped=0`.
- Given blok `run` kroku Edge z `ci.yml` zapisany do pliku tymczasowego `.ps1`, when biegnie w `pwsh` na ALDER, then drukuje wersję Edge (np. `158.0.…`) i daje exit 0; when biegnie z `${env:ProgramFiles(x86)}` i `$env:ProgramFiles` ustawionymi na pusty folder tymczasowy, then drukuje komunikat o braku `msedge.exe` i daje exit 1.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decyzje (auto, 2026-12-03, Plan 2.8): `timeout-minutes: 60` (bramka ok. 15 min na ALDER, zapas na wolniejszy runner; brief: „hojnie”); bramka bez własnych parametrów czasu, by zestaw był ten sam co lokalnie; brak `msedge.exe` to `exit 1` kroku Edge (AD-19); `pull_request` bez filtrów; `-Ref ci` daje folder logów `ci-gate`.
- Mutacje w pamięci: edycja węzłów `YamlStream` i zapis przez `YamlStream.Save` albo zamiana tekstu z kotwicą, która musi istnieć. Wybór należy do Dev; warunek: test widzi, że kopia się zmieniła.
- `pull_request:` bez wartości `YamlStream` czyta jako pusty skalar; reguła przyjmuje pusty skalar albo pustą mapę.
- Ryzyka resztkowe (sprawdza dopiero bieg na GitHubie w odbiorze): self-test `check-browserhost-cdp-reset` idzie na runnerze gałęzią „elevated” (`tools/check-browserhost-cdp-reset.ps1:172-175`), której ALDER bez podniesienia nie uruchamia; `Win32MonitorLookupTests` czyta monitor główny; czas bramki na runnerze nieznany.

## Verification

**Commands:**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CiWorkflowTests"` -- expected: exit 0; tylko pętla TDD, nie zapis dowodu.
- `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml` -- expected: brak trafień, exit 1.
- `pwsh -NoProfile -File <tmp>\edge-version.ps1` (blok `run` kroku Edge skopiowany bez zmian), raz zwykle i raz z procesu-rodzica, który ustawił obie zmienne `ProgramFiles` na pusty folder tymczasowy -- expected: wersja i exit 0, potem komunikat i exit 1.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.8 *> "$env:TEMP\mediastation-briefs\2.8-dev-test-<k>.log"` -- expected: exit 0, `DOTNET … failed=0 skipped=0`, `CHECKS runs=14 failed=0`, `GATE PASS`. Jego krok `dotnet-test` to jedyny pełny bieg `dotnet test --filter "Category!=Desktop"`; w TRX (`%TEMP%\mediastation-briefs\2.8-gate\trx`) są testy `CiWorkflowTests`. Zapisz polecenie, exit, pełny SHA commitu, linie `DOTNET`/`CHECKS`/`GATE`, ścieżkę logu i nazwę każdego czerwonego testu.

**Manual checks (if no CLI):**
- Bieg `ci.yml` na GitHubie po pushu (zielony na `master`, Done when 3): `not-applicable`, powód `brak pushu w buildzie`; sprawdza go odbiór użytkownika.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie; ticket nie uruchamia aplikacji, Edge ani konta. Każda taka pozycja: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (Plan 2.8, 2026-12-03, ran on ALDER, board `B760 Pro RS/D4`; baza `bfda4eb87b7b38dd363f90134055de53c7b0a2c9`, `git merge-base --is-ancestor` exit 0). Zatrzymanie po planowaniu (`Halt after planning.`).

- Testów w tej sesji nie uruchomiono: brak logów `2.8-plan-test-<k>.log`, brak czerwonych testów do zapisania. Ostatni pełny bieg bramki to bieg 2.6 (`7276dcb0237b7fc3d941c78bcb23faa73936fd4b`): `DOTNET passed=5821 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`.
- Render skilla dał `[WinError 5]` przy publikacji; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).
- Delegaci: dwa podagenty Explore (podsumowanie planów 2.4–2.6; przegląd zależności bramki na czystym runnerze `windows-latest`).
