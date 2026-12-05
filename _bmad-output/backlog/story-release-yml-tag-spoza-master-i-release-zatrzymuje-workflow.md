---
id: 33
type: story
title: "`release.yml`: tag spoza `master` i `release/*` zatrzymuje workflow, a wydanie stabilne jest jawnie „latest”"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-89"
remote: "nimbalyst://MED-89"
tracker_status: backlog
---

# `release.yml`: tag spoza `master` i `release/*` zatrzymuje workflow, a wydanie stabilne jest jawnie „latest”

## Description

Decyzja użytkownika (2026-12-05): strategia wydań to opcja a1 z `_bmad-output/research-release-strategy/research-release-strategy.md` (gałąź `release/x.y` z `master`), z regułami P3 i P6. Dziś `release.yml` buduje każdy tag `v*`, na której gałęzi by nie leżał, a `gh release create` dla wydania stabilnego nie ustawia „latest” jawnie. GitHub wybiera „latest” po dacie commita wydania, więc łatka starej linii albo tag na starszym commicie może przejąć lub stracić „latest” (analiza, §1.2 i §5). Ticket dodaje krok, który zatrzymuje workflow, gdy commit tagu nie leży na `origin/master` ani na `origin/release/*`, i ustawia „latest” jawnie: tylko dla wersji bez sufiksu. Zachowanie dla tagów z `master` zostaje: tak wyszło `v0.3.0`. Ticket nie jest związany z wydaniem `v0.3.0` (już opublikowane) i nie ma pierwszeństwa przed innymi biletami, ale ma być zrobiony przed następnym wydaniem.

## Requirements

1. **Tag poza `master` i `release/*` zatrzymuje workflow**
   **Given** `release.yml` i tag `v<semver>`
   **When** workflow biegnie
   **Then** po kroku odczytu wersji i przed bramką jest krok, który sprawdza, że commit tagu jest przodkiem `origin/master` albo któregoś `origin/release/*` (`git merge-base --is-ancestor`)
   **And** gdy commit nie jest przodkiem żadnej z tych gałęzi, krok kończy się błędem (`exit 1`) z komunikatem po angielsku, a bramka, pakiet i publikacja się nie wykonują
2. **Krok ma dane, których potrzebuje**
   **Given** `actions/checkout` pobiera domyślnie jeden commit
   **When** krok sprawdza pochodzenie tagu
   **Then** checkout ma pełną historię (`fetch-depth: 0`) albo krok dociąga `origin/master` i `origin/release/*` jawnie, tak że sprawdzenie nie przechodzi ani nie pada przez płytki klon
3. **Wydanie stabilne jest jawnie „latest”**
   **Given** wersja bez sufiksu (`1.2.3`)
   **When** krok publikacji woła `gh release create`
   **Then** dodaje flagę `--latest` (gh 2.88: `--latest`, `--latest=false` wyłącza; zweryfikowane w `gh release create --help`)
4. **Wydanie z sufiksem zostaje prerelease i nie jest „latest”**
   **Given** wersja z sufiksem (`1.2.3-rc.1`)
   **When** krok publikacji woła `gh release create`
   **Then** dodaje `--prerelease` i nie dodaje `--latest`
5. **Tagi z `master` działają jak dziś**
   **Given** tag na commicie z `master`
   **When** workflow biegnie
   **Then** krok z kryterium 1 przechodzi, a reszta kroków, ich kolejność, aktywa (zip i `.sha256`), `--verify-tag`, `--title` i `--generate-notes` są bez zmian
6. **Testy czytają tekst workflow i padają na asercji**
   **Given** `ReleaseWorkflowTests` i fixtury tekstu `release.yml` (kopia poprawna i kopie zepsute w pamięci, jak dla reguł `Gate` i `Order`)
   **When** reguły sprawdzają krok pochodzenia tagu, jego miejsce w kolejności, głębokość checkoutu i flagi `--latest` i `--prerelease`
   **Then** prawdziwy plik daje zero problemów, a każda zepsuta kopia (brak kroku, krok po bramce, krok bez `exit 1`, brak `--latest`, `--latest` przy sufiksie, brak pełnej historii) daje co najmniej jeden problem
   **And** nowe testy padają na starym `release.yml` asercją z komunikatem, nie błędem kompilacji
7. **Dokumentacja opisuje krok**
   **Given** `docs/release.md`
   **When** czytamy sekcję „What the workflow does” i „How to make a release”
   **Then** lista kroków ma krok sprawdzający gałąź tagu (po angielsku, krótko), jest zdanie, że tag musi leżeć na `master` albo `release/*` i że gałąź trzeba wypchnąć przed tagiem, oraz zdanie, że wydanie stabilne jest „latest”, a z sufiksem prerelease

## Verify

- Na bieżącej maszynie (zapisz jej nazwę w planie): `dotnet build -c Release` bez błędów i `dotnet test --filter "Category!=Desktop"` zielone, raz, przez bramkę: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` daje `GATE PASS`.
- Czerwona asercja przed zmianą: testy kryteriów 1, 2, 3, 4 i 6 czytają tekst `release.yml` i fixtury, więc nie potrzebują nowych typów. Na starym pliku padają na `Assert` z komunikatem (brak kroku, brak `--latest`), nie na kompilacji. Plan zapisuje nazwy czerwonych testów i komunikaty.
- `actionlint`, jeśli jest na maszynie; inaczej plan zapisuje, że go nie ma.
- Rzeczywisty bieg workflow nie jest możliwy: live checks off, brak sieci. Żywy punkt (tag z gałęzi obcej zatrzymuje workflow, tag z `master` i `release/*` przechodzi, stabilne wydanie ma znacznik „Latest”): `not-applicable`, powód `live checks off`. Sprawdza go użytkownik przy następnym wydaniu; `ci.yml` po pushu (robi go użytkownik) jest końcowym sprawdzeniem bramki.

## Boundaries

- Must not change: wyzwalacz (`push` tagów `v*`), uprawnienia, lista dozwolonych akcji, kolejność `wersja → bramka → pakiet → sprawdzenie → publikacja` poza wstawieniem nowego kroku, aktywa wydania, `--verify-tag`.
- Poza zakresem: tworzenie gałęzi `release/*`, skrypt `release-manifest`, cofanie merge'y, Updater i `src/`. `tools/check-release-package.ps1` zmienia się tylko wtedy, gdy build wykaże, że jej kontrola czyta flagi publikacji; inaczej zostaje.

## References

- parent — _bmad-output/backlog/backlog.md
- research — _bmad-output/research-release-strategy/research-release-strategy.md, §1.2, §5, §6 (P3, P6, ticket 6)
- source — .github/workflows/release.yml
- test — tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs
- doc — docs/release.md

## Notes

- Decision: dwa bilety z decyzji użytkownika o strategii wydań (a1, reguła P3; 2026-12-05 (auto)). Ten bilet nie jest związany z `v0.3.0`, nie ma pierwszeństwa, ale ma wejść przed następnym wydaniem.
- Decision: `--latest` dla wersji bez sufiksu; wersja z sufiksem dostaje tylko `--prerelease`, bez `--latest=false`. GitHub nie robi z prerelease „latest”, więc druga flaga nic nie dodaje, a jej zgodność z `--prerelease` nie jest sprawdzona (2026-12-05 (auto)). Flaga `--latest` jest w gh 2.88.1 (`gh release create --help`); API `make_latest` nie jest potrzebne.
- Decision: krok stoi zaraz po odczycie wersji, przed bramką, żeby obcy tag nie zużywał godziny runnera (2026-12-05 (auto)). Test kolejności (`OrderProblems`, „The steps run in the order…”) i test kroku publikacji (`Steps()[^1]`) zmieniają się razem z plikiem.
- Decision: ryzyko `medium`: zły krok zablokuje wydanie dobrego tagu albo przepuści obcy tag, a bieg workflow nie jest tu możliwy (2026-12-05 (auto)). Sprawdzenie ponad kryteria: przy następnym wydaniu użytkownik widzi krok w biegu `release` i znacznik „Latest”.
- Decision: bez zmian w architekturze i UX; AD-13 i AD-20 opisują workflow, ale nie jego krok pochodzenia, więc wejście do builda nie wymaga ich zmiany (2026-12-05 (auto)). Open: jeśli build uzna, że AD-13 ma wymieniać ten krok, wraca to do Winstona jako osobne zadanie; ticket nie edytuje architektury.
- Assumption: tag `v*` wskazuje commit (`github.sha`) osiągalny z `origin/master` albo `origin/release/*` po pełnym fetchu; tag adnotowany też (2026-12-05 (auto)).
