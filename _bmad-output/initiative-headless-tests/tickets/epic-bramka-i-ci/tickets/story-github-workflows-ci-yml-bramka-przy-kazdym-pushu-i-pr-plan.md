---
title: '.github/workflows/ci.yml: bramka przy każdym pushu i PR'
type: chore
ticket: '8'
created: '2026-12-03'
status: built
baseline_revision: 'bfda4eb87b7b38dd363f90134055de53c7b0a2c9'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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
- [x] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- nowa klasa (bez cechy `Desktop`): funkcje reguł na tekście (wyzwalacze, runner i job, uprawnienia, zakazany tekst, akcje i wersje z `release.yml`, kroki i ich kolejność, powłoka `pwsh` kroku bramki, brak `${{` w `run`, `timeout-minutes` od 30 do 120), `[Fact]` na pliku dla każdej reguły i `[Theory]` na każdym wierszu macierzy I/O -- napisz najpierw, czerwona bez pliku.
- [x] `.github/workflows/ci.yml` -- nowy workflow według Always; nagłówek z komentarzem (ticket 2.8, AD-20: co robi, że bez konta i bez sekretów, że publikację robi `release.yml`).

**Acceptance Criteria:**
- Given repo z `ci.yml`, when biegnie `dotnet test --filter "Category!=Desktop"` (krok `dotnet-test` bramki), then wszystkie testy `CiWorkflowTests` są w TRX jako `Passed`, w tym przypadki z zepsutymi kopiami (sekret, `schedule`, obca akcja).
- Given `ci.yml`, when biegnie `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml`, then nie ma trafień (exit 1).
- Given drzewo z tym ticketem, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.8`, then ostatnia linia to `GATE PASS`, exit 0, `skipped=0`.
- Given blok `run` kroku Edge z `ci.yml` zapisany do pliku tymczasowego `.ps1`, when biegnie w `pwsh` na ALDER, then drukuje wersję Edge (np. `158.0.…`) i daje exit 0; when biegnie z `${env:ProgramFiles(x86)}` i `$env:ProgramFiles` ustawionymi na pusty folder tymczasowy, then drukuje komunikat o braku `msedge.exe` i daje exit 1.

## Implementation Notes

- Dev 2.8, ALDER, 2026-12-03. Render skilla dał `[WinError 5]`; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).
- Pliki: `.github/workflows/ci.yml` (nowy, 59 linii), `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` (nowy). Nic poza tym; `release.yml`, `run-gates.ps1`, `docs/release.md`, `AGENTS.md` bez zmian.
- Test napisany pierwszy i czerwony bez pliku (21 z 23 czerwonych: brak `ci.yml`; zielone zostały dwa testy bez pliku), potem `ci.yml` i zielone 23 z 23.
- Mutacje w pamięci: zamiana tekstu z kotwicą (`Replace` wywala test, gdy kotwicy brak) i `Assert.NotEqual(original, broken)`. Tekst `ci.yml` i `release.yml` jest normalizowany do LF przed kotwicami (checkout może mieć CRLF).
- Krok Edge: pętla po `${env:ProgramFiles(x86)}` i `$env:ProgramFiles`, `Test-Path`, `VersionInfo.ProductVersion`; pusty folder daje komunikat i `exit 1`.
- Poprawki z przeglądu (commit `0eefd48`): reguła kroków wymaga dokładnie `./tools/run-gates.ps1 -Ref ci` i linii kodu wyjścia (żadnego innego parametru); klucze kroku tylko `name`, `uses`, `with`, `run`, `shell` (bez `if`, `continue-on-error`, `env`); klucze workflow tylko `name`, `on`, `permissions`, `jobs`; zakazany tekst bez względu na wielkość liter i z `secrets[`, `github.token`; `exit 1` musi stać w gałęzi `if (-not $edge)`; reguły nie rzucają na dziwnym YAML (job nie jest mapą, dwa użycia tej samej akcji w `release.yml`); dziesięć nowych wierszy macierzy (po jednym na każdy poddział reguły).
- Decyzja (auto, 2026-12-03, Dev 2.8): reguła „zakazany tekst" czyta cały plik, także komentarze (sprawdzenie Verify (2) to `grep` całego pliku).

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 24 findings — high 0, medium 6, low 15, false 3, maybe-false 0
- findings:
  - Blind Hunter:
    - `[low]` `[patch]` poddziały reguł (filtr `pull_request`, `global-json-file`, node, kolejność x86/native, `Start-Process`, kod wyjścia bramki) bez wiersza macierzy — dodane wiersze `pull-request-filter`, `dotnet-no-global-json`, `node-wrong-cache`, `edge-order`, `edge-start`, `gate-no-exit-code`.
    - `[medium]` `[patch]` krok bramki da się wyłączyć (`continue-on-error`, `if`) bez czerwonego testu — klucze kroku tylko z listy, klucze workflow tylko z listy, wiersze `gate-continue-on-error`, `edge-if`, `secret` (env na górze).
    - `[low]` `[reject]` brak diagnostyki po czerwonym biegu — `upload-artifact` zakazany przez intencję (Never); log bramki idzie na konsolę runnera.
    - `[low]` `[reject]` podwójny bieg (push i PR) i brak `concurrency` — wyzwalacze i zakaz `concurrency` to wprost intencja (Always, Never).
    - `[low]` `[reject]` akcje na ruchomych tagach, `persist-credentials` — intencja każe tej samej wersji co `release.yml`; poprawka to więcej niż bezpośrednia korekta i zmiana polityki.
    - `[false]` `[reject]` twarde wartości (Node `'24'`, wersje z `release.yml`) — intencja je zadaje; test czyta wersje akcji z `release.yml` celowo.
    - `[low]` `[patch]` zakazany tekst: duże i małe litery, `secrets[`, `github.token` — `OrdinalIgnoreCase` i dwa wpisy na liście; wiersz `secret-uppercase`.
    - `[low]` `[patch]` `exit 1` jako podłańcuch (`exit 10`, komentarz) — regex na gałąź `if (-not $edge) { ... exit 1 ... }`.
    - `[low]` `[patch]` `JobProblems` rzuca, gdy job nie jest mapą — zwraca problem.
    - `[false]` `[reject]` zmiany „spoza diffu" (`YamlDotNet`, `-Ref ci`, dokumentacja) — `YamlDotNet` jest już w csproj (plan, Code Map); `-Ref` działa (bramka biegła z `-Ref 2.8`); dokumentacja to zakres ticketu 2.9.
    - `[low]` `[reject]` release niezależny od CI — poza intencją (ticket 2.9, `release.yml` bez zmian).
  - Edge Case Hunter:
    - `[medium]` `[patch]` dodatkowy parametr `run-gates.ps1` (`-SelfTest`, `-StubCase`, `-LogDir`...) przechodzi — krok musi być dokładnie `-Ref ci` plus linia kodu wyjścia; wiersz `gate-extra-switch`.
    - `[medium]` `[patch]` `continue-on-error`, `if`, `env` na kroku — jak wyżej (klucze kroku).
    - `[low]` `[patch]` sekret bez literalnego `secrets.` (`secrets['X']`, `SECRETS.X`, `github.token`) — jak wyżej; `${{` w `env`/`with` blokuje lista kluczy (`env` zabronione, `with` tylko setup).
    - `[low]` `[patch]` job nie jest mapą — jak wyżej.
    - `[low]` `[patch]` `exit 1` w dowolnym miejscu kroku Edge — jak wyżej.
    - `[low]` `[patch]` dwa użycia tej samej akcji w `release.yml` rzucają `ArgumentException` — `ToLookup`, `First`.
    - `[medium]` `[patch]` (claim) tekst „tylko `-Ref ci`" kontra kod sprawdzający dwie nazwy — jak wyżej (dokładne porównanie).
    - `[low]` `[patch]` (claim) `exit 1` tylko jako podłańcuch — jak wyżej.
  - Verification Gap:
    - `[medium]` `[patch]` dodatkowe przełączniki bramki — jak wyżej.
    - `[medium]` `[patch]` `continue-on-error` i `if` na kroku — jak wyżej.
    - `[low]` `[reject]` (Other) podwójny bieg dla gałęzi z PR — decyzja intencji; kosztu nie ruszamy.
  - Intent Alignment (opis, bez zaleceń):
    - `[low]` `[reject]` oczekiwanie intencji (werdykt na GitHubie) leży na runnerze, a testy czytają tekst pliku — nieusuwalne w tym tickecie (Never: bez pushu); sprawdza je odbiór użytkownika (Manual checks).
    - `[false]` `[reject]` `IndexOf("$env:ProgramFiles")` może trafić w `${env:ProgramFiles(x86)}` — ta druga forma ma `${env:`, nie `$env:`; wiersz `edge-order` pokazuje, że kolejność jest sprawdzana.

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

## Verification record (Dev 2.8, ALDER, 2026-12-03)

Maszyna: ALDER (płyta `B760 Pro RS/D4`). Baza `bfda4eb87b7b38dd363f90134055de53c7b0a2c9`: `git merge-base --is-ancestor` exit 0.

- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CiWorkflowTests"` — pętla TDD, nie dowód. Bez `ci.yml`: exit 2, 21 czerwonych z 23. Z `ci.yml` (`2722dca`): exit 0, 23 z 23. Po poprawkach z przeglądu (`0eefd48`): exit 0, 33 z 33.
- `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml` — exit 1, brak trafień (na `2722dca`; `ci.yml` nie zmienił się w `0eefd48`).
- Blok `run` kroku Edge zapisany do `%TEMP%\mediastation-briefs\2.8-edge\edge-version.ps1` (11 linii), `pwsh -NoProfile -File`: zwykły bieg drukuje `Edge version: 158.0.4370.45`, exit 0; z procesu-rodzica z obiema zmiennymi `ProgramFiles` ustawionymi na pusty folder: komunikat `msedge.exe was not found in Program Files (x86) or in Program Files.`, exit 1.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.8 *> %TEMP%\mediastation-briefs\2.8-dev-test-1.log` na `2722dcac7ce314a9b4cf32866d76d5b0b092f3af`: exit 0; `DOTNET passed=5844 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE PASS`. W TRX 23 testów `CiWorkflowTests`, wszystkie `Passed`. Czerwonych testów: brak.
- To samo polecenie po poprawkach z przeglądu (kod testu zmieniony), log `%TEMP%\mediastation-briefs\2.8-dev-test-2.log`, na `0eefd487182062258418ba8bf320f036ffbe0afd`: exit 0; `DOTNET passed=5854 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE PASS`. W TRX (`%TEMP%\mediastation-briefs\2.8-gate\trx`) 33 testy `CiWorkflowTests`, wszystkie `Passed`, w tym wszystkie 9 wierszy macierzy I/O (sekret, `schedule`, obca akcja, inna wersja akcji, `tags`, zapis, artefakt, inny runner, brak bramki) i 10 dodatkowych. Czerwonych testów: brak.
- Matrix Test Audit: każdy wiersz macierzy ma test `A_broken_copy_is_reported_by_the_rule_for_it(row: …)`, który biegł i przeszedł; wiersz „Plik zgodny” pokrywa osiem `[Fact]` na pliku.
- Pozycje żywe: `not-applicable`, powód `live checks off`. Bieg `ci.yml` na GitHubie: `not-applicable`, powód `brak pushu w buildzie` (sprawdza go odbiór użytkownika).

## Auto Run Result

Status: built (Dev 2.8, ALDER, 2026-12-03; baza `bfda4eb87b7b38dd363f90134055de53c7b0a2c9`; commity `2722dcac7ce314a9b4cf32866d76d5b0b092f3af` i `0eefd487182062258418ba8bf320f036ffbe0afd`, plus commit planu).

- Zmiana: nowy workflow `ci.yml` (AD-20): jeden job na `windows-latest`, push na każdą gałąź i PR bez filtrów, `contents: read`, kroki checkout, .NET, Node, wersja Edge, bramka `./tools/run-gates.ps1 -Ref ci` jako ostatni krok. Nowa klasa `CiWorkflowTests` (33 testy): osiem reguł jako funkcje na tekście, każda sprawdza plik i zepsute kopie w pamięci.
- Pliki: `.github/workflows/ci.yml` (nowy workflow), `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` (reguły, `[Fact]` na pliku, `[Theory]` na 23 wiersze zepsutych kopii), plan.
- Przegląd (thorough, cztery soczewki): 24 uwagi, patche zastosowane w `0eefd48` (dokładne wywołanie bramki, klucze kroków i workflow, wielkość liter, gałąź `exit 1`, odporność na dziwny YAML, wiersze dla poddziałów), zero odroczonych, odrzucone: diagnostyka po czerwonym biegu, podwójny bieg push+PR, ruchome tagi akcji, release niezależny od CI, werdykt na runnerze niemożliwy do sprawdzenia w buildzie (powody w Review Triage Log).
- Zalecany przegląd następczy: `true`. Dwa wpisy `medium` zostały załatane (dokładne wywołanie bramki; klucze kroków `if`/`continue-on-error`/`env`), patche: high 0, medium 2, low 5. Niezweryfikowane ryzyko: nowe ograniczenia w `StepProblems` i `JobProblems` (lista dozwolonych kluczy kroku i workflow) nie przeszły drugiego, niezależnego przeglądu i mogą być zbyt ścisłe dla przyszłej, uprawnionej edycji `ci.yml`.
- Weryfikacja: opis w „Verification record” wyżej; ostatni bieg bramki `GATE PASS`, `skipped=0`.
- Ryzyka resztkowe (sprawdza dopiero bieg na GitHubie w odbiorze): self-test `check-browserhost-cdp-reset` idzie na runnerze gałęzią „elevated”; `Win32MonitorLookupTests` czyta monitor główny; czas bramki na runnerze nieznany (limit 60 min); Edge z obrazu `windows-latest` może zmienić wersję.
- Render skilla dał `[WinError 5]`; ponowiony przez `tools/render-skill-retry.py`. Delegaci: cztery podagenty przeglądu (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment), każdy blokująco.

## Independent review

Review 2.8, ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-03. Skill `bmad-review`, pełny przegląd: soczewki adversarial, edge-case-hunter (z planem jako `claims`), verification-gap; structure i prose nie dotyczą kodu. Treść: `git diff master...HEAD` bez `_bmad-output` (`ci.yml`, `CiWorkflowTests.cs`). Sekcji `## Review Triage Log` ani `also_consider` z `## Auto Run Result` nie przyjęto bez sprawdzenia. Baza `bfda4eb87b7b38dd363f90134055de53c7b0a2c9`: `git merge-base --is-ancestor` exit 0. Wszystkie decyzje: (auto).

### Triage

28 uwag (adversarial 13, edge-case-hunter 12, verification-gap 3): patch 17, defer 6, reject 5. Uwagi kilku soczewek o tym samym miejscu mają wspólny punkt (overlap to sygnał). Numery: A = adversarial, E = edge-case-hunter, VG = verification-gap, w kolejności raportu soczewki (pełna lista w `%TEMP%\mediastation-briefs\2.8-review-handoff.md`).

Patch (commit `7d6fcbe6b8daed94f5b0b871ee32321aa95b51d2`):
- A4: komentarz kroku Edge w `ci.yml` mówił, że testy Edge bramki używają Edge z obrazu; `Invoke-EdgeStep` w `tools/run-gates.ps1:442` to dziś placeholder. Komentarz mówi teraz, że bramka nie ma jeszcze kroku Edge (epic-kontrakt-strony-headless). Blok `run` bez zmian.
- E1, E2, E10 (claim): `StepProblems` nie ograniczał liczby kroków; dodatkowy krok `run` (np. zapis do `GITHUB_PATH`) albo drugi `setup-node` przechodził. Teraz dokładnie pięć kroków. Wiersze `extra-step`, `duplicate-node`, `step-after-gate`.
- A11, E3, E4, E11 (claim): `with` nie był sprawdzany (checkout z `ref`, dodatkowe wejście `setup-dotnet`). Teraz każda akcja ma dokładną listę wejść (`checkout`: brak; `setup-dotnet`: `global-json-file`; `setup-node`: trzy), a krok `run` nie ma `with`. Wiersze `checkout-with`, `dotnet-extra-input`.
- A9, E5, E6: `${{` był sprawdzany tylko w `run`; `with`, `name` i `toJSON(secrets)` przechodziły. Reguła `RunExpressions` zastąpiona regułą `Expressions`: cały plik bez `${{` (jak reguła zakazanego tekstu). Wiersz `expression-in-with`.
- E9: `defaults.run` mógł mieć `working-directory`, co omijało listę kluczy kroku. Teraz `defaults` ma tylko `run.shell`. Wiersz `defaults-working-directory`.
- E7: inne formy startu Edge (`Invoke-Item`, `&$edge`, `Process]::Start`, `saps`, `start $edge`) nie były na liście; lista rozszerzona, bez względu na wielkość liter. Wiersz `edge-invoke-item`.
- E8: `exit 1` w napisie spełniał regex. Teraz `exit 1` musi być osobną linią w gałęzi `if (-not $edge)`. Wiersz `edge-exit-in-string`.
- E12 (claim „reguły nie rzucają na dziwnym YAML”): `Load` rzucał na pustym, wielodokumentowym albo złym YAML. Teraz zwraca `null` i reguły zgłaszają problem. Nowa teoria `A_strange_file_gives_problems_and_no_exception` (5 wejść).
- A10: `ReleaseActionVersion` rzucał niejasny wyjątek, gdy `release.yml` nie ma akcji. Teraz `Assert` z nazwą akcji.
- VG2: brak wiersza dla dodatkowego klucza `permissions` i dla kroku po bramce. Wiersze `extra-permission`, `step-after-gate`.

Defer (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`):
- A1, A12 → DW-410: limit joba 60 min równy limitowi kroku bramki 60 min; zawieszony krok kończy job bez raportu. Intencja przypina `timeout-minutes: 60` i zakazuje parametrów bramki.
- A3 → DW-411: cztery pliki `MediaStation.App.Tests` z API Win32 bez cechy `Desktop` biegną na runnerze; `release.yml:50` z tego powodu uruchamia tylko Core. Sprawdza pierwszy bieg na GitHubie.
- VG1, VG3 → DW-412: „jedyne CI projektu” w `release.yml:2`, `docs/release.md:4`, `ReleaseWorkflowTests.cs:8` i czas przyszły w `run-gates.ps1:4`; te pliki są w Never ticketu 2.8 (ticket 2.9).
- A7 → DW-413: podwójne `npm ci` na czystym runnerze (`BuildWeb` i krok `npm-ci`); zmiana bramki poza zakresem.

Reject:
- A2 (brak `upload-artifact` dla logów bramki): intencja, Never (artefakty).
- A5 (podwójny bieg push+PR, brak `concurrency`): intencja, Always (wyzwalacze) i Never (`concurrency`).
- A6 (wywołanie w procesie zamiast `pwsh -File`): `run-gates.ps1:93` ustawia własne `$ErrorActionPreference = 'Continue'`, więc `stop` z opakowania GitHuba nie działa w skrypcie; postać wywołania przypina intencja (Always).
- A8 (zakazany tekst także w komentarzach): decyzja (auto) Dev 2.8; Verify (2) to `grep` całego pliku.
- A13 (testy `ci.yml` w Core blokują release przy rozjeździe wersji akcji): sprzężenie zamierzone (intencja: te same wersje co `release.yml`); rozjazd jest czerwony już na pushu, przed tagiem.
### Verification record (Review 2.8, ALDER, 2026-12-03)

- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CiWorkflowTests"` — pętla, nie dowód: exit 0, 48 z 48 (33 wcześniejsze, 10 nowych wierszy macierzy, 5 dziwnych plików). Brak ostrzeżeń kompilatora w `CiWorkflowTests.cs`.
- `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml` — exit 1, brak trafień (na `7d6fcbe`).
- Blok `run` kroku Edge bez zmian względem `0eefd48`, więc dowód kroku Edge z Verification record Dev 2.8 nadal obowiązuje.
- Merge check: `dotnet test --filter "Category!=Desktop" *> %TEMP%\mediastation-briefs\2.8-review-test-1.log`, raz, na `7d6fcbe6b8daed94f5b0b871ee32321aa95b51d2`: exit 0; `total: 5869, failed: 0, succeeded: 5869, skipped: 0`. Czerwonych testów: brak.
- Pozycje żywe: `not-applicable`, powód `live checks off`. Bieg `ci.yml` na GitHubie: `not-applicable`, powód `brak pushu w buildzie`.