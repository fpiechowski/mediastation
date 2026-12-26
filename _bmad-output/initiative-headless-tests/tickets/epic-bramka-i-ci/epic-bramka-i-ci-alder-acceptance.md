---
epic: epic-bramka-i-ci
type: acceptance-plan
machine: ALDER
base_head: 51385f4f
created: 2026-12-23
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-bramka-i-ci na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór drugiej epiki inicjatywy `initiative-headless-tests`: „Bramka testów i CI w GitHub Actions” (MED-18, `covers: [R7, R8, R10]`). Wszystkie 17 ticketów (2.1–2.17: dwanaście z cięcia i pięć remediacji 2.13–2.17) mają status `done` i są scalone. Retro daje werdykt maszyny `accepted-with-open-items` (close-out 2026-12-03, `master` `6a57bbf`, bramka `GATE PASS`). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po twoim słowie „accepted”.

To jest plan tylko części tej epiki. Jeden odbiór całej inicjatywy przyjdzie później (`acceptance=coached`). Wtedy przechodzisz punkty tego planu razem z planami innych epik.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Stan kodu: `master` `51385f4f`. Sesja przygotowania nie uruchomiła aplikacji, Edge, żadnego `tools/check-*`, testu `Desktop`, bramki ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run`. Nie zrobiła pushu, nie utworzyła gałęzi na GitHubie i nie uruchomiła workflow. Przeczytała tylko listę biegów `ci.yml` i log jednego biegu (`gh run list`, `gh run view`, odczyt).

Epika zmienia bramkę testów, workflowy i testy. Jedyna zmiana produktu to `ProcessAppHost.TryReportExisting` (ticket 2.12, commit `424e2e0`); jej dowód to testy w bramce. Odbiór sprawdza to, czego build nie mógł pokazać: biegi `ci.yml` na GitHubie (Done when 3 i czerwony workflow z Done when 4).

## Co odbieramy

- **Każdy push dostaje werdykt bez pulpitu i bez konta (R7).** Workflow `.github/workflows/ci.yml` biegnie na `windows-latest` przy każdym pushu na każdą gałąź i przy każdym PR. Nie używa sekretów ani konta Netflix. Woła jeden skrypt: `tools/run-gates.ps1 -Ref ci`.
- **Jedna bramka dla wszystkich (R10).** Ten sam skrypt `tools/run-gates.ps1` wołają: `merge_checks` Leadów (`_bmad/custom/fp-lead-core.toml`), `ci.yml` i `release.yml`. Bramka uruchamia testy .NET bez cechy `Desktop`, testy web, czyste checki `tools/check-*` i `-SelfTest` każdego żywego checku, w Windows PowerShell 5.1 i w pwsh 7.
- **Pominięcia są widoczne (R8).** Bramka drukuje linię `DOTNET passed=<n> failed=<n> skipped=<n> desktopExcluded=<n>`. Pominięty test (`skipped` powyżej 0) daje czerwoną bramkę. Strażnik L0 (`DesktopTraitGuardTests`) wymaga cechy `Desktop` od każdej klasy testu, która używa API pulpitu.
- **Czerwony test daje czerwony werdykt.** Jeden zepsuty test daje linię `FAIL <krok>` z nazwą testu, ostatnią linię `GATE FAIL` i kod różny od 0. Workflow jest wtedy czerwony.
- **Stabilny zestaw.** Epika naprawiła niestabilne testy (DW-348, DW-405, DW-395, DW-406, DW-414, DW-415), zanim bramka zaczęła rozstrzygać merge.
- **Co znaczy „accepted”.** Projekt przyjmuje bramkę i `ci.yml` jako strażnika każdego pushu. Sofia zamyka epikę. Otwarte wpisy DW zostają u właścicieli z tabeli niżej.

## Źródła

- Epika: `epic-bramka-i-ci.md` (Done when 1–4, linie 25–30; Notes, linie 43–51).
- Retro: `epic-bramka-i-ci-retrospective.md`: „Spec-to-implementation reconciliation” (linie 88–97), „Wynik napraw” (linie 113–131), „Behavior verification” (linie 133–156), „Do odbioru użytkownika” U1–U3 (linie 209–237), „Acceptance verdict” (linie 251–263).
- Tickety i plany: `tickets/` (17 plików ticketów i 17 planów), `tickets/tickets.toml`. Plan 2.10 (linie 158–195) ma lokalne próby `GATE FAIL`.
- Handoff Epic Leada: nie ma go już w `%TEMP%\mediastation-briefs`. Fakty z niego są w retro.
- Wymagania: `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R7 (linia 36), R8 (linia 37), R10 (linia 39).
- Kod (stan `51385f4f`): `.github/workflows/ci.yml`, `.github/workflows/release.yml` (linia 88: `./tools/run-gates.ps1 -Ref release`), `_bmad/custom/fp-lead-core.toml` (`merge_checks`, linie 46–48), `tools/run-gates.ps1`, `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` (lista `DesktopTraitExceptions`, linia 48), `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`, `tests/MediaStation.Core.Tests/ExitCodeTests.cs` (linia 12, próba U2).
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy w tabeli właścicieli niżej).

## Ewidencja maszynowa

Bramka epiki (z retro, nie z tej sesji): pełna bramka `tools/run-gates.ps1 -Ref retro2` na `6a57bbf` (`master` po 2.13–2.17), ALDER, 2026-12-03: wszystkie 21 kroków `PASS`, `DOTNET passed=5907 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`, kod 0, ok. 16,4 min (retro, linie 148–154). Lokalny dowód `GATE FAIL`: trzy próby w planie 2.10 (linie 158–195), kod 1, potem bieg kontrolny `GATE PASS`.

Biegi `ci.yml` na GitHubie (odczyt tej sesji, 2026-12-23, `gh run list --workflow ci.yml`). `origin/master` to `1b431986` (2026-12-14). Lokalny `master` jest 329 commitów dalej (epiki po tej epice).

| Bieg | Commit | Data | Wynik | Przyczyna czerwieni (z logu) |
|---|---|---|---|---|
| 49750872416 | `1b431986` | 2026-12-16 | success | — |
| 49034447886 | `105f5993` | 2026-12-12 | success | — |
| 48989339342 | `4b4a6a85` | 2026-12-12 | failure | `FAIL npm-test-edge` (L3 na runnerze; DW-492, `open`) |
| 48968758560 | `b6d169c7` | 2026-12-12 | failure | `FAIL npm-test-edge` (5 testów L3), `FAIL coverage-map` |
| 47528468239 | `fd635b63` | 2026-12-05 | success | — |
| 47514805056 | `dfeb4429` | 2026-12-05 | success | — |
| 47432934678 | `61d8fc16` | 2026-12-04 | success | — |
| 47373998021 | `0775b415` | 2026-12-04 | failure | `failed: MediaStation.App.Tests.SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` (DW-443, `done 2026-12-05`) |

Log biegu 49750872416 (ostatni zielony, job `gate`, 08:12–08:57 UTC, ok. 45 min wobec limitu joba 90 min): `PASS dotnet-test 574.5 s`, `PASS npm-test-edge 282.2 s`, `PASS selftests 1055.5 s`, `PASS coverage-map 8.9 s`, `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `EDGE version=159.0.4402.55`, `MAP covered=33 live-only=252 gap=0`, `GATE PASS`. Ten bieg zawiera klasy DW-411 i `RunGatesSelfTestTests` (krok `dotnet-test`, `failed=0`). Akcje `actions/checkout@v7`, `actions/setup-dotnet@v6` i `actions/setup-node@v7` się rozwiązały.

Na GitHubie nie ma biegu na gałęzi próbnej. U2 (czerwony workflow) jeszcze nie biegł.

Build aplikacji pominięty (odstępstwo od `quick.md`, decyzja E2 niżej).

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Polecenia na ALDER, w głównym checkoucie `C:\Users\fpiec\mediastation`. Bramkę w CI uruchamia runner GitHuba. | Brief Initiative Leada podaje ALDER. Punkty nie potrzebują UM760. |
| E2 | Bez buildu aplikacji. | Żaden punkt nie uruchamia aplikacji. Jedyna zmiana produktu (`424e2e0`) ma dowód w testach bramki (retro, linia 135). |
| E3 | Sesja tylko czytała biegi GitHuba (`gh run list`, `gh run view`). Push `master`, gałąź próbna i jej usunięcie należą do ciebie. | Push to działanie na zewnątrz repo. Retro (U1, U2) daje je tobie. |
| E4 | Gałąź próbna U2 powstaje z `origin/master` w osobnym worktree. | Główny checkout zostaje czysty. Gałąź ma tylko jeden commit ponad `origin/master`, więc czerwień ma jedną przyczynę. |
| E5 | Tabela wymagań R7, R8, R10 stoi w sekcji `## Werdykty wymagań` przed końcowym `## Werdykty`. Końcowy `## Werdykty` ma jeden wiersz na ticket (17), z pustą kolumną werdyktu. | Brief prosi o tabelę Rn. Skrypty wydania czytają ostatni `## Werdykty` po pozycji kolumn `| Tracker | Ticket | Werdykt | Podstawa |` (`tools/release-manifest.ps1`, opis `verdict`). Tabela Rn w tym miejscu zgubiłaby werdykty ticketów. Kolumna „Podstawa” podaje punkty, które obejmują ticket (propozycja). |

## Polecenia

Każde polecenie uruchamiasz w oknie PowerShell 7 (`pwsh`). Żadne nie uruchamia aplikacji, Edge ani niczego na koncie Netflix. Żadne nie jest żywym checkiem, więc żadne nie potrzebuje `-Manual`. `gh` musi być zalogowany do repo `fpiechowski/mediastation`.

P1, push `master` i bieg `ci.yml` (Q1, Q2; bieg na runnerze ok. 45 min):

```powershell
cd C:\Users\fpiec\mediastation
git fetch origin
git rev-list --count origin/master..master
git push origin master
gh run list --workflow ci.yml --branch master --limit 3
```

Weź `databaseId` najnowszego biegu (pierwsza kolumna ID w wyniku) i wpisz go za `<id>`:

```powershell
gh run watch <id>
gh run view <id> --json conclusion,startedAt,updatedAt
gh run view <id> --log | Select-String -Pattern 'GATE (PASS|FAIL)| DOTNET | RUNNER | CHECKS | MAP | EDGE |(PASS|FAIL) [a-z-]+ [0-9.]+ s|failed: '
```

Gdy nie chcesz teraz pushować `master`, pomiń `git push`. Przeczytaj wtedy bieg 49750872416 (`<id>` = `49750872416`).

P2, strażnik L0 lokalnie (Q2; nieobowiązkowe; ok. 1–2 min; test bez cechy `Desktop`, bez okien):

```powershell
cd C:\Users\fpiec\mediastation
dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"
```

P3, jeden zestaw w trzech miejscach (Q3; tylko odczyt):

```powershell
cd C:\Users\fpiec\mediastation
git grep -n "run-gates.ps1" -- .github/workflows _bmad/custom/fp-lead-core.toml
```

P4, gałąź próbna z zepsutym testem (Q4, U2; bieg na runnerze ok. 15–45 min):

```powershell
cd C:\Users\fpiec\mediastation
git fetch origin
git worktree add ..\mediastation-u2 -b trial/u2-gate-fail origin/master
cd ..\mediastation-u2
$t = 'tests/MediaStation.Core.Tests/ExitCodeTests.cs'
(Get-Content -Raw $t).Replace('("Ok", 0),', '("Ok", 1),') | Set-Content -NoNewline $t
git diff --stat
git commit -am "test: break ExitCodeTests on purpose (U2 trial, do not merge)"
git push -u origin trial/u2-gate-fail
gh run list --workflow ci.yml --branch trial/u2-gate-fail --limit 1
```

`git diff --stat` ma pokazać jeden plik i jedną zmienioną linię. Weź `databaseId` biegu i wpisz go za `<id>`:

```powershell
gh run watch <id>
gh run view <id>
gh run view <id> --log | Select-String -Pattern 'FAIL dotnet-test|failed: |GATE (PASS|FAIL)'
```

Potem usuń gałąź próbną i worktree:

```powershell
cd C:\Users\fpiec\mediastation
git push origin --delete trial/u2-gate-fail
git worktree remove ..\mediastation-u2 --force
git branch -D trial/u2-gate-fail
```

P5, końce linii `deferred-work.md` (Q5; tylko odczyt):

```powershell
cd C:\Users\fpiec\mediastation
git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md
```

## Decyzje (auto) do ewentualnego cofnięcia (U3)

Każdą możesz cofnąć w odpowiedzi przy Q5 (podaj numer i co ma być zamiast). D1–D15 to lista U3 retro (linie 221–236); D16 to decyzja Sofii z Notes epiki. Kolumna „Stan na `51385f4f`” mówi, co zmieniło się po epice.

| # | Decyzja | Stan na `51385f4f` |
|---|---|---|
| D1 | 2.14: przypadek `no-host` self-testu bramki biegnie w Windows PowerShell 5.1, nie w pwsh (pwsh z MSIX dopisuje sobie PATH). Self-test i test xUnit `RunGatesSelfTestTests` wymagają `pwsh.exe` w PATH. Przypadek `step-timeout` ma 15 s na krok. | `RunGatesSelfTestTests` przechodzi na runnerze (bieg 49750872416, `failed=0`). |
| D2 | 2.15: deterministyczny test sondy Moonlight nie wykrywa cofnięcia `424e2e0` (dowód to stres i test (b)). Brak testu `Stop` po adopcji. | DW-408 `open`. |
| D3 | 2.16: lista wyjątków `DesktopTraitExceptions` zamiast cechy `Desktop` dla czterech klas DW-411 (`PowerNotificationsHarnessTests`, `SessionEndSignalSourceTests`, `SystemEventsDisplayChangeSourceTests`, `Win32MonitorLookupTests`). | Lista jest w `DesktopTraitGuardTests.cs:48`. Klasy przechodzą na runnerze; `desktopExcluded=110` bez zmiany. DW-411 `done 2026-12-03`. |
| D4 | 2.17: LF dla `deferred-work.md` w `.gitattributes`, bez commitu normalizacji. | Sprawdzasz w P5. |
| D5 | 2.13: 21 miejsc wyścigu w `MoonlightHostTests` odłożone do DW-420, nie do 2.15. | DW-420 `done 2026-12-04`. |
| D6 | Tickety 2.11 (DW-405) i 2.12 (DW-395, DW-406) dodała Sofia przed tracerem 2.4. | Bez zmiany. |
| D7 | 2.3 przyjęty na dowodzie `SingleInstanceTests`, ze złagodzonym verify (1) (`d8fd52f`). | DW-348 `done 2026-12-02`. |
| D8 | 2.9 rozpoczęty przed merge'em 2.7. | Bez zmiany. |
| D9 | 2.1 i 2.7 scalone po twoim commicie `660e7c5` (pliki z twoimi niezacommitowanymi zmianami). | Bez zmiany. |
| D10 | Wzrost czasu bramki z ok. 9 do ok. 15 min na ALDER (2.6, decyzja Ticket Leada). | Dziś ok. 31 min na ALDER (`fp-lead-core.toml:47`) i ok. 45 min na runnerze (bieg 49750872416); kroki dodały późniejsze epiki. |
| D11 | `-NoDesktop` pomija też 7 przypadków headless Edge `fetch-interceptor-live*` (2.6). | Zastąpione: od ticketu 4.7 te przypadki biegną pod `-NoDesktop` (`tools/check-checks-module.ps1`, opis `-NoDesktop`). |
| D12 | Wpis `Desktop` w `merge_checks` biega tylko `Category=Desktop` (2.7). | Zastąpione: `merge_checks` nie ma dziś wpisu `Desktop`; testy `Desktop` biegną tylko w żywym biegu (`fp-lead-core.toml:42-44`, AD-21). |
| D13 | `release.yml` testuje przez bramkę w konfiguracji domyślnej, nie `Release`; `package.ps1` publikuje `Release` (2.9, retro D7). | Bez zmiany. |
| D14 | `timeout-minutes: 60` w `ci.yml` równy limitowi kroku (2.8, DW-410). | Zastąpione twoją decyzją 2026-12-13: `timeout-minutes: 90` w `ci.yml` i `release.yml` (backlog-38). DW-410 ma w rejestrze nadal `status: open`. |
| D15 | 2.11 przyjęty przy 4 z 5 biegów klasy; 2.12 przyjęty z jedną czerwienią testu DW-405; AC4 2.2 przyjęte przy `-explicit` zamiast `--explicit`. | Bez zmiany. |
| D16 | Sofia, 2026-12-02 (auto): zielony i czerwony bieg na GitHubie wymaga pushu, więc Done when 3 i czerwony workflow z Done when 4 sprawdza twój odbiór (Q1, Q4). | Q1 ma już zielone biegi na `master` (tabela ewidencji); Q4 nie biegł. |

## Właściciele otwartych wpisów DW

Stan na `51385f4f`. Wpisy z retro, które są dziś `done` albo `resolved`: DW-348, DW-405, DW-409, DW-411, DW-414, DW-415, DW-416 (artefakt logów bramki w `ci.yml`, backlog-37), DW-418, DW-419, DW-420.

| Wpis | Co mówi | Co to znaczy dla ciebie |
|---|---|---|
| DW-347 | Bramka liczy pominięcia; wpis czeka na zamknięcie po stronie żywego biegu (częściowe zamknięcie 6.15). | Bez wpływu na Q1–Q4. |
| DW-407 | Strażnik L0 nie widzi kilku dróg do pulpitu. | Nowa klasa z innym API pulpitu może przejść bez cechy `Desktop`. |
| DW-408 | Brak testu `Stop` po adopcji sondy. | Bez wpływu na Q1–Q4. |
| DW-410 | Limit joba wobec limitu kroku. | `timeout-minutes: 90` już jest (D14). Zapisz w Q1 czas biegu na runnerze. |
| DW-413 | `ci.yml` instaluje `web/` dwa razy. | Kosztuje czas biegu na runnerze. |
| DW-417 | Commit w PR uruchamia bramkę dwa razy. | Push w P4 bez PR daje jeden bieg. |
| DW-492 | Przyczyna `cdp timeout: Page.navigate` w L3 na runnerze nie jest widoczna w logu. | Czerwień `npm-test-edge` w Q1 to znany problem runnera; zapisz ją jako ewidencję, nie jako regresję tej epiki. |

## Poza odbiorem

- Bieg `release.yml` na tagu `v*` nie wchodzi do odbioru. Tag publikuje GitHub Release i należy do ciebie (retro, linia 237). Notes epiki (linia 51): następny tag dopiero po pushu `master` i zielonym `ci.yml`.

## Szybki odbiór, 2026-12-23, HEAD 51385f4f, ALDER

Kryterium: Q1–Q4 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q5 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki. Czerwień `npm-test-edge` z DW-492 w Q1 nie jest błędem tej epiki: zapisz ją i powtórz bieg z GitHuba (`gh run rerun <id>`).

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Zielony `ci.yml` na `master` (U1, R7) | Push `master` uruchamia `ci.yml` na `windows-latest`, bez sekretów i bez konta. Bieg kończy się sukcesem przed limitem 90 min. | Polecenie P1. Oczekiwane: `conclusion` = `success`; w logu `GATE PASS`, linia `DOTNET ... failed=0 skipped=0 desktopExcluded=110`, linia `CHECKS runs=... failed=0`, żadna linia `FAIL <krok>`. Zapisz czas biegu (`updatedAt` minus `startedAt`; ostatnio ok. 45 min). Bez pushu przeczytaj bieg 49750872416. | 3 |
| Q2 | Liczba pominięć w raporcie bramki (R8) | Bramka drukuje `skipped` i `desktopExcluded`. Pominięty test daje czerwoną bramkę. Strażnik L0 przechodzi. | W logu z P1 znajdź linię `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110`. Nieobowiązkowo polecenie P2: oczekiwane `Passed!` i `Failed: 0`. | 1 |
| Q3 | Jeden zestaw bramki w trzech miejscach (R10) | `ci.yml`, `release.yml` i `merge_checks` wołają ten sam skrypt `tools/run-gates.ps1`, bez innych przełączników poza `-Ref` (i `-SelfTest` samej bramki w `merge_checks`). Krok `selftests` uruchamia `-SelfTest` każdego żywego checku. | Polecenie P3. Oczekiwane: `ci.yml` z `./tools/run-gates.ps1 -Ref ci`, `release.yml:88` z `./tools/run-gates.ps1 -Ref release`, `fp-lead-core.toml:47` i `:48` z `tools/run-gates.ps1`. W logu z P1: `PASS selftests`. | 2 |
| Q4 | Zepsuty test daje czerwony workflow (U2) | Push gałęzi z jednym zepsutym testem uruchamia `ci.yml`. Bramka daje `FAIL dotnet-test` z nazwą testu i `GATE FAIL`. Workflow jest czerwony. Job zapisuje artefakt z logami bramki. | Polecenie P4. Oczekiwane: `conclusion` = `failure`; w logu `FAIL dotnet-test`, `failed: MediaStation.Core.Tests.ExitCodeTests.Exit_codes_have_exactly_the_pinned_names_and_values` i `GATE FAIL`; `gh run view <id>` pokazuje artefakt `gate-logs-ci-1`. Potem usuń gałąź (koniec P4). | 4 |
| Q5 | Decyzje (auto) epiki (U3) | Decyzje D1–D16 zostają, chyba że któraś jest dla ciebie zła. LF dla `deferred-work.md` działa. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia” i tabelę DW. Polecenie P5: oczekiwane `i/lf w/lf attr/text eol=lf`. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |

| # | Wynik | Dowód |
|---|---|---|
| Q1 | | |
| Q2 | | |
| Q3 | | |
| Q4 | | |
| Q5 | | |

## Werdykty wymagań

Werdykt każdego wymagania wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`.

| Rn | Wymaganie | Werdykt | Uwaga |
|---|---|---|---|
| R7 | Testy bez pulpitu i `-SelfTest` żywych checków biegną w GitHub Actions przy każdym pushu; dowód: zielony bieg workflow na `master`. | | Q1, Q4 |
| R8 | Bramka `dotnet test` liczy pominięte testy z cechą `Desktop` i pokazuje ich liczbę. | | Q2 |
| R10 | `-SelfTest` każdego żywego checku biegnie przy każdym tickecie i w CI; `merge_checks` i workflow CI wołają ten sam zestaw. | | Q3 |

## Werdykty

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-26 | initiative-headless-tests/epic-bramka-i-ci/2.1 | | Q5 (D9) |
| MED-27 | initiative-headless-tests/epic-bramka-i-ci/2.2 | | Q2, Q5 (D15) |
| MED-28 | initiative-headless-tests/epic-bramka-i-ci/2.3 | | Q1, Q5 (D7) |
| MED-29 | initiative-headless-tests/epic-bramka-i-ci/2.4 | | Q1, Q2, Q4 |
| MED-30 | initiative-headless-tests/epic-bramka-i-ci/2.5 | | Q1, Q3 |
| MED-31 | initiative-headless-tests/epic-bramka-i-ci/2.6 | | Q1, Q5 (D10, D11) |
| MED-32 | initiative-headless-tests/epic-bramka-i-ci/2.7 | | Q3, Q5 (D9, D12) |
| MED-33 | initiative-headless-tests/epic-bramka-i-ci/2.8 | | Q1, Q4, Q5 (D14) |
| MED-34 | initiative-headless-tests/epic-bramka-i-ci/2.9 | | Q3, Q5 (D8, D13) |
| MED-35 | initiative-headless-tests/epic-bramka-i-ci/2.10 | | Q4 |
| MED-36 | initiative-headless-tests/epic-bramka-i-ci/2.11 | | Q1, Q5 (D6, D15) |
| MED-37 | initiative-headless-tests/epic-bramka-i-ci/2.12 | | Q1, Q5 (D6, D15) |
| MED-38 | initiative-headless-tests/epic-bramka-i-ci/2.13 | | Q1, Q5 (D5) |
| MED-39 | initiative-headless-tests/epic-bramka-i-ci/2.14 | | Q1, Q5 (D1) |
| MED-40 | initiative-headless-tests/epic-bramka-i-ci/2.15 | | Q1, Q5 (D2) |
| MED-41 | initiative-headless-tests/epic-bramka-i-ci/2.16 | | Q1, Q2, Q5 (D3) |
| MED-42 | initiative-headless-tests/epic-bramka-i-ci/2.17 | | Q5 (D4) |
