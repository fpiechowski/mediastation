---
title: 'technical research: strategia wydań, tylko zaakceptowane funkcje'
type: 'technical+codebase'
topic: 'release strategy: ship only accepted features'
decision: 'Jak wydać wersję, która ma tylko zaakceptowane funkcje, gdy master ma też funkcje bez akceptacji'
source: 'brief recon-release-strategy.md od sesji "Program lead: mediastation" (2026-12-04)'
status: complete
preset: 'standard'
validation: 'normal'
shape: 'select'
repository_commit: '0775b4157f0b14b1f5088de8ee7b295b7246d2d0'
machine: 'ALDER'
created: '2026-12-04'
updated: '2026-12-04'
claims: {verified: 17, unverified: 9, overturned: 0}
---

# Strategia wydań: tylko zaakceptowane funkcje

**Decyzja, której służy ten dokument:** jak wydać wersję, która ma tylko zaakceptowane funkcje, gdy `master` ma też funkcje bez akceptacji (pytanie użytkownika: wersja 2.0.0, potem 10 funkcji na `master`, 7 zaakceptowanych).

**Podstawa:** commit `0775b41` (lokalny `master`), ostatni tag `v0.2.0` = `35badb2`. Analizę zrobiono na ALDER. Kod czytano przez `git show 0775b41:<ścieżka>`. Ta analiza nie zmienia kodu.

**Dowody:** pliki w `digests/` i rejestr `.memlog.md`. "Analizator A" to `digests/analyzer-release-ci-updater.md` (wydanie, CI, Updater). "Analizator B" to `digests/analyzer-config-and-switches.md` (konfiguracja, przełączniki, paczka). Analizatory nie znały pytania użytkownika (firewall badawczy). Digest `digests/lead-history-and-process.md` napisała sesja, która znała pytanie.

**Pojęcia:** `MED-n` to numer ticketu w trackerze Nimbalyst. `rc` to release candidate. "Bez akceptacji" znaczy: werdykt inny niż `accepted`, także brak werdyktu. "Wydanie" to GitHub Release, "paczka" to plik zip z aplikacją.

## Streszczenie: rekomendacja w 10 linijkach

1. Wybór: opcja a1 (= d2 w §3). Gałąź `release/x.y` powstaje z `master` w dniu wydania. Na niej agent cofa (revert) merge'e ticketów bez akceptacji. Gałąź nigdy nie wraca do `master`.
2. `master` zostaje gałęzią "edge". Leady pracują jak dziś, a odbiór dalej nie blokuje merge'a [13].
3. Kod aplikacji nie musi się zmienić: release workflow, Updater i porządek SemVer już obsługują tę metodę [1][2][4][23].
4. P1: merge ticketu ma trailery `Ticket:` i `Tracker: MED-n`. Dziś temat merge'a ma tylko ref ticketu [8].
5. P2: odbiór zapisuje werdykt dla każdego ticketu. Dziś werdykt ma tylko epika albo wiersz scenariusza w planie odbioru [11].
6. P3: werdyktu wymaga tylko merge, który zmienia kod produktu (`src/`, `web/` poza testami). Od `v0.2.0` to 4 merge'e z 31 [9]. Dalsze warunki P4–P8: §6.2.
7. Nowy skrypt `release-manifest` buduje łańcuch merge → ticket → MED-n → werdykt. Pokazuje też zależności: `after`, wspólne pliki, próbny revert przez `git merge-tree` [10].
8. Dzień wydania: agent buduje manifest. Gdy wszystko ma `accepted`, agent daje tag na `master`. W innym przypadku agent tworzy `release/x.y`, cofa funkcje bez akceptacji, uruchamia bramkę i daje tag `vX.Y.0-rc.1`. Użytkownik robi szybki odbiór na UM760. Potem agent daje tag `vX.Y.0`.
9. Poprawka do wydania: najpierw ticket na `master`, potem `git cherry-pick -m 1` na gałąź wydania ("upstream first") [19][20].
10. Koszt: jedna epika, około 8–10 ticketów, prawie same skrypty i skille. Ryzyko 1: revert może zepsuć zaakceptowaną funkcję, a testy tego nie wykryją. Ryzyko 2: config z polem wyciętej funkcji jest błędny dla wydanej wersji [6].

**Do decyzji użytkownika:** kto używa wersji stabilnej (§7) i reguła ścieżek P3 (§6.2). **Pewność:** wysoka dla faktów o repo; koszt w ticketach i oceny w macierzy to szacunek autora (§4, §6).

## 1. Stan dziś: czemu tag z `master` nie daje "tylko zaakceptowanych"

### 1.1 Jak działa wydanie

- Wydanie startuje tylko od wypchniętego tagu `v*`. Wersja pochodzi tylko z tagu (`^v(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)$`) [1]. Workflow buduje commit, na który wskazuje tag: `.github/workflows/release.yml:7-9 (on) @ 0775b41`, `.github/workflows/release.yml:31-34 (Read the version from the tag) @ 0775b41`.
- Workflow uruchamia bramkę `tools/run-gates.ps1 -Ref release`, potem `tools/package.ps1`, `tools/check-release-package.ps1` i `gh release create` (`.github/workflows/release.yml:22-80 (steps) @ 0775b41`).
- Wersja z łącznikiem (`-rc.1`) dostaje flagę `--prerelease` [2] (`.github/workflows/release.yml:78 (Publish the GitHub Release) @ 0775b41`).
- Workflow nie sprawdza, na jakiej gałęzi leży tag ani czy CI przeszło dla tego commita (analizator A: brak takiego kroku w `release.yml`). Tag na dowolnej gałęzi działa.
- `ci.yml` uruchamia tę samą bramkę przy pushu na każdą gałąź (`branches: ['**']`) i przy każdym PR [3] (`.github/workflows/ci.yml:6-9 (on) @ 0775b41`).

### 1.2 Jak działa Updater

- Kanał `release` pyta `releases/latest` i ocenia tylko pierwszy element odpowiedzi. Kanał `prerelease` pyta listę 30 wydań i bierze najwyższą akceptowalną wersję SemVer [4] (`src/MediaStation.App/Update/Updater.cs:312-320 (SourceUrl) @ 0775b41`, `src/MediaStation.Core/Update/UpdateOffer.cs:37-64 (Decide) @ 0775b41`, `src/MediaStation.Core/Update/UpdateOffer.cs:98-107 (Choose) @ 0775b41`).
- Updater odrzuca wersję równą albo starszą (`notNewer`, `src/MediaStation.Core/Update/UpdateOffer.cs:53 (NotNewer) @ 0775b41`). Wersja nigdy się nie cofa.
- Porządek wersji (`src/MediaStation.Core/Supervise/VersionOrder.cs:13-52 (Compare) @ 0775b41`) jest taki jak w SemVer 2.0.0: `1.2.0-rc.1 < 1.2.0`, `rc.2 < rc.10` [23].
- `rejected-versions.json` blokuje dokładnie jedną wersję. Na kanale `prerelease` Updater bierze wtedy następną akceptowalną (`src/MediaStation.Core/Update/UpdateOffer.cs:63 (rejected) @ 0775b41`).
- GitHub wybiera "latest" po dacie commita wydania (`created_at`), nie po SemVer. Parametr `make_latest` (`true`, `false`, `legacy`) to zmienia; domyślnie `true` [24].
- **Kanał `update.channel` przyszedł z ticketem backlog-31 (`a7d51fe "Merge ticket/backlog-31: update.channel release or prerelease in settings.json"`, 2026-12-03).** `v0.2.0` nie ma tego pola. Instalacja `v0.2.0` widzi tylko `releases/latest` [5].

### 1.3 Jak praca trafia na `master`

- Lead scala ticket po bramce na wyniku scalenia: `git merge --no-ff <branch>`. Potem usuwa worktree i gałąź ticketu [12] (`.agents/skills/fp-lead-core/references/ticket-builds.md:44 (merge --no-ff) @ 0775b41`). Po merge'u jedynym śladem funkcji w historii jest commit merge.
- Procedura nie podaje formatu wiadomości merge'a ani trailerów [12].
- Od 2026-12-02 odbiór jest domyślnie `headless`: Leady budują epiki, przygotowują plany odbioru i zostawiają epiki otwarte [13] (`_bmad/custom/fp-lead-core.toml:8-14 (acceptance) @ 0775b41`).
- Skutek: `master` ma zawsze pracę bez odbioru. Dowód: `v0.2.0` zawiera `c0b5c1c`, bazę planu `_bmad-output/backlog/backlog-2026-12-01-acceptance.md` (7 ticketów). Ten plan ma `status: in-progress` i puste wyniki S1–S50 [11].
- Aplikacja nie ma mechanizmu feature flag [7]. Są tylko przełączniki diagnostyczne, tryby CLI, stała `SHELL_DEV_SERVER` dla Debug i `update.channel` (analizator B, tabela przełączników).
- Konfiguracja jest ścisła. Nieznane pole w `settings.json`, `apps.json` albo `input.json` daje błąd konfiguracji. Te pliki nie mają pola wersji ani migracji [6] (`src/MediaStation.Core/Config/ConfigValidation.cs:684-698 (ConfigJson) @ 0775b41`). Przy błędzie konfiguracji Orchestrator nie startuje (`src/MediaStation.App/CompositionRoot.cs:335-339 (ConfigError) @ 0775b41`), a supervisor zapisuje taką wersję jako odrzuconą (`src/MediaStation.Core/Supervise/SupervisorRun.cs:309 (ConfigErrors) @ 0775b41`).

### 1.4 Co trzeba wiedzieć, żeby wydać tylko zaakceptowane

Do decyzji potrzebny jest łańcuch: merge → ticket → MED-n → werdykt odbioru. Do tego dwie informacje: czy merge zmienia produkt i od czego zależy.

| Ogniwo | Gdzie jest dziś | Luka |
|---|---|---|
| merge → ref ticketu | temat merge'a, dwie formy (`Merge ticket 3.10: …`, `Merge ticket/backlog-30: …`), część bez tytułu (`f4fdbf5 Merge ticket/2.1`) [8] | ref jest unikalny tylko w jednej inicjatywie; brak trailerów, epiki, MED-n |
| ref → epika, MED-n | `uv run _bmad/method/scripts/tickets.py --project-root . status` (`tracker_id`) | działa dla aktywnej inicjatywy; po zmianie inicjatywy stare refy (np. `7.33`) trzeba szukać inaczej |
| ticket → werdykt | epika `status=done` znaczy "przyjęta przez użytkownika"; backlog: tabela `## Wyniki` w `*-acceptance.md` | status ticketu `done` znaczy "scalony", nie "przyjęty"; brak werdyktu per ticket |
| merge → zmienia produkt? | trzeba policzyć `git diff --name-only M^1 M -- src web` | brak reguły ścieżek |
| zależności | `after`/`blocks` w drzewie (`tickets.toml`); wspólne pliki tylko z diffów | brak jednego widoku |
| gałąź ticketu | usunięta po merge'u [12] | zostaje tylko commit merge |

### 1.5 Okno `v0.2.0..0775b41` (stan realny)

256 commitów: 31 merge'y ticketów, 78 commitów bezpośrednio na `master` i 147 commitów wewnątrz scalonych gałęzi ticketów. Commity bezpośrednie zmieniają tylko `_bmad-output/`, `.agents/`, `_bmad/`, `tools/` i `AGENTS.md`. Kod produktu zmieniają tylko 4 merge'e [9]:

| Merge | Ticket | MED | Kod produktu | Odbiór |
|---|---|---|---|---|
| `c9f26e8` | backlog-29, długi Home wysyła klawisz Windows | MED-14 | 5 plików (`src/MediaStation.Core/Input/*`, `Orchestrator.*`) | brak planu odbioru; plan backlogu nazywa go "poza tym planem" (`_bmad-output/backlog/backlog-2026-12-01-acceptance.md:35 (MED-14) @ 0775b41`) |
| `a7d51fe` | backlog-31, `update.channel` | MED-44 | 6 plików (`Settings.cs`, `Updater.cs`, `GitHubRelease.cs`, `UpdateEndpoint.cs`, `UpdateOffer.cs`, `CompositionRoot.cs`) | brak planu odbioru |
| `2228c5e` | backlog-30, kafelek PC otwiera aplikację Moonlight | MED-43 | 11 plików (m.in. `AppsConfig.cs`, `ConfigValidation.cs`, `Contracts/Messages.cs`, `ContractJson.cs`) | brak planu odbioru |
| `b7e0a2c` | 2.12, dwa flaky testy | MED-37 | 1 plik (`src/MediaStation.App/Hosts/ProcessAppHost.cs`) | epika `epic-bramka-i-ci` otwarta, bez pliku `*-acceptance.md` |

Pozostałe 27 merge'y to bramka, mapa pokrycia i testy (`epic-bramka-i-ci`, `epic-mapa-pokrycia`). Nie zmieniają paczki.

Symulacja `git merge-tree` (bez zmian w drzewie) [10]:
- cherry-pick na `v0.2.0`: backlog-29 czysto; backlog-31 konflikt tylko w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`; backlog-30 konflikt w `tests/MediaStation.Core.Tests/ConfigValidationTests.cs`. Jego hunk zależy od zmiany backlog-31.
- revert na `0775b41`: każdy merge ma konflikt modify/delete na własnym pliku planu w `_bmad-output/`; revert backlog-31 ma też konflikt w `ConfigValidationTests.cs` (z backlog-30) i w `deferred-work.md`.
- Wniosek: większość konfliktów jest w plikach procesu, których paczka nie zawiera. Jedno sprzężenie dotyczy kodu testów: backlog-30 ↔ backlog-31.

## 2. Wymagania

Bramki twarde:
- **H1.** Wydanie zawiera dowolny zaakceptowany podzbiór (7 z 10) i nie zawiera kodu funkcji bez akceptacji. Źródło: pytanie użytkownika.
- **H2.** Odbiór nie blokuje merge'y Leadów. Źródło: decyzja użytkownika z 2026-12-02 [13].
- **H3.** Zgodność z Updaterem: wersja rośnie, kanały `release` i `prerelease` [4].

Kryteria z wagą (waga 3 = najważniejsze):
- **K1 (3)** pewność, że paczka ma tylko zaakceptowany kod;
- **K2 (3)** koszt bieżący na każdy ticket;
- **K3 (3)** wpływ na przepływ Leadów (1–3 tickety równolegle; od `v0.2.0` było 31 merge'y w 3 dni);
- **K4 (2)** koszt wdrożenia;
- **K5 (2)** ryzyko w dniu wydania (konflikty, zepsuta funkcja);
- **K6 (1)** zgodność z konfiguracją i Updaterem.

## 3. Opcje

Sekcje 3–6 używają scenariusza użytkownika: tag `v2.0.0`, 10 funkcji, 7 zaakceptowanych. To nie jest stan repo. Stan repo jest w §1.5 (`v0.2.0`).

### a1) `release/x.y` z `master`, revert merge'y bez akceptacji

**Scenariusz (10 funkcji, 7 zaakceptowanych):**
1. Manifest od `v2.0.0` do `master`: 10 merge'y produktu, 7 `accepted`, 3 bez akceptacji.
2. `git switch -c release/2.1 <sha z master>`.
3. Dla każdego z 3 merge'y, od najnowszego:
   a. `git revert -m 1 --no-commit <M>`.
   b. `git restore --source=HEAD --staged --worktree -- _bmad-output _bmad .agents AGENTS.md`. To przywraca pliki procesu.
   c. Commit `revert: MED-n not accepted`.
4. Uruchom bramkę lokalnie. Wypchnij gałąź. `ci.yml` uruchomi bramkę automatycznie [3].
5. Daj tag `v2.1.0-rc.1`. To jest prerelease [2]. Zrób szybki odbiór na UM760: lista 7 funkcji.
6. Daj tag `v2.1.0` na tym samym commicie. To jest wydanie stabilne z `make_latest` [24].
7. Te 3 funkcje są nadal na `master`. Gdy przejdą odbiór, wejdą do `release/2.2` z nowego `master`, bo `release/2.1` nie wraca do `master`. Revert reverta jest potrzebny tylko wtedy, gdy funkcja ma wejść do łatki `2.1.x` [14].

**Zależności.** Revert funkcji, od której zależy funkcja zaakceptowana, daje konflikt albo czerwoną bramkę. To jest sygnał, nie cichy błąd. Bramka nie wykryje zależności semantycznej, którą testy omijają. W realnym oknie revert backlog-31 konfliktuje z backlog-30 w pliku testu [10].

**SemVer i Updater.** Stabilne `X.Y.Z` z gałęzi wydania; łatki `X.Y.Z+1` na tej gałęzi. Brak zmian w kodzie Updatera [4].

**Bramka CI.** Bez zmian: gałąź `release/*` dostaje `ci.yml` [3], tag dostaje bramkę w `release.yml` [1]. Do sprawdzenia: czy krok `coverage-map` przechodzi, gdy revert usuwa testy (sekcja 7).

**Leady i odbiór.** Leady bez zmian poza trailerami merge'a. Odbiór zapisuje werdykt per ticket. Kandydat `rc` dostaje krótki odbiór.

**Koszt wdrożenia.** Około 8–10 ticketów (sekcja 6.4).

### a2) `release/x.y` z ostatniego tagu, cherry-pick zaakceptowanych

**Scenariusz:**
1. Manifest jak w a1.
2. `git switch -c release/2.1 v2.0.0`.
3. `git cherry-pick -m 1 <M>` dla 7 merge'y w kolejności z `master` [15]. Każdy konflikt zatrzymuje pick [15].
4. Bramka, `rc`, odbiór, tag, jak w a1.

**Zależności.** Pick merge'a, którego hunk zależy od merge'a bez picka, daje konflikt: backlog-30 na `v0.2.0` bez backlog-31 [10]. Merge'e infrastruktury (bramka, testy) nie wchodzą, więc gałąź ma starą bramkę, albo trzeba je też wybrać (27 merge'y w realnym oknie). Cherry-pick tworzy kopie commitów z nowym SHA [16].

**SemVer, Updater, CI, Leady.** Jak w a1.

**Kiedy a2 jest lepsza od a1:** (1) bez akceptacji jest więcej niż połowa funkcji; (2) pod wieloma merge'ami leży duża zmiana bez akceptacji; (3) łatka idzie na starą linię wydań.

**Koszt.** Jak a1, ale więcej konfliktów, bo baza gałęzi oddala się od `master`.

### b) Feature flagi, wydanie wszystkiego z `master`

**Jak działa.** Każda funkcja dostaje release toggle. W dniu wydania funkcje bez akceptacji są wyłączone. Dziś mechanizmu nie ma [7]. Są dwa wzorce w kodzie: pole w `settings.json` albo właściwość MSBuild → stała kompilacji (jak `SHELL_DEV_SERVER` w `src/MediaStation.App/MediaStation.App.csproj:72-73 (SHELL_DEV_SERVER) @ 0775b41`).

**Scenariusz:**
1. Plan każdego z 10 ticketów dodaje toggle i testy obu stanów.
2. Dzień wydania: 3 toggle wyłączone w domyślnych wartościach. Tag na `master`.
3. Po odbiorze: toggle włączony, potem ticket usunięcia toggle (10 ticketów usunięcia).

**Zależności.** Funkcja włączona, która woła wyłączoną, musi znać stan flagi. Liczba kombinacji rośnie [17][18].

**SemVer i Updater.** Jedna linia wersji z `master`. Pierścień `prerelease` może mieć flagi włączone w `settings.json` urządzenia.

**Konfiguracja.** Ścisły odczyt [6]: nazwa flagi nieznana starszej wersji daje błąd konfiguracji i odrzucenie wersji przez supervisor. Sekcja flag musi być wolnym słownikiem.

**Bramka CI.** Testy obu stanów każdej żywej flagi. Czas bramki rośnie [18].

**Leady i odbiór.** Etap planu każdego ticketu produktu dodaje flagę. Sofia dodaje ticket usunięcia. Zmian kontraktów, schematu konfiguracji i refaktorów nie da się wyłączyć flagą. Przykłady z okna: backlog-30 zmienia `Contracts/Messages.cs` i `ContractJson.cs`; 2.12 zmienia `ProcessAppHost.cs` [9]. Kod bez akceptacji i tak jest w paczce jako "latent code" [17].

**Koszt.** Mechanizm 2–3 tickety, zmiana procesu 2–3 tickety, potem stały narzut: toggle w każdym tickecie produktu i ticket usunięcia. Release toggle powinien żyć tydzień, najwyżej dwa [17]. Tutaj odbiór czeka na koniec epiki, więc toggle żyje dłużej.

### c) Bramka odbioru przed `master`

**Jak działa.** Leady scalają do gałęzi integracyjnej (`next`) albo do gałęzi epiki. Do `master` wchodzi tylko praca po odbiorze.

**Scenariusz:**
1. 10 funkcji na `next`; 7 zaakceptowanych.
2. Do `master` musi wejść tylko 7. To znowu cherry-pick albo revert (jak a1/a2), chyba że jednostką jest cała epika na swojej gałęzi.
3. Z gałęziami epik: gałąź epiki wchodzi do `master` po odbiorze epiki. Podział 7 z 10 wewnątrz epiki dalej wymaga revertu albo cherry-picka.

**Zależności.** Epika z `after` na epice bez odbioru musi powstać na jej gałęzi (stacked branches). Długie gałęzie dają konflikty między epikami. Merge queue nie pomaga: pilnuje poprawności technicznej w kolejności FIFO, nie odbioru [22].

**SemVer i Updater.** `master` zawsze gotowy do wydania; build z `next` jako prerelease.

**Bramka CI.** Bramka dwa razy: przy merge'u do `next` i do `master`.

**Leady i odbiór.** Zmiana obejmuje: bazę worktree (dziś `master`, domyślne `-Base` w `tools/ensure-worktree-base.ps1`), merge'e Epic i Backlog Leada, `phase.py` i status drzewa. Odbiór blokuje integrację, więc ta opcja łamie H2 [13].

**Koszt.** 10–15 ticketów w skillach `fp-*` i skryptach. Wolniejszy przepływ.

### d) Mieszane: `master` = edge/prerelease, `stable` = awans

**Jak działa.** `master` dostaje tagi prerelease dla pierścienia testowego. Wersja stabilna to awans. Wszystko zależy od reguły awansu:
- **d1, awans prefiksu:** tag stabilny na commicie `master`, gdy każdy merge produktu do tego commita ma werdykt `accepted`. Bez revertów. Nie daje 7 z 10, gdy 3 funkcje bez akceptacji nie leżą na końcu. Łamie H1.
- **d2, awans przez gałąź wydania:** to jest a1 z kanałami.

**SemVer i Updater.** Porządek SemVer [23] i `VersionOrder.cs` dają: `2.1.0-dev.5 < 2.1.0-rc.1 < 2.1.0 < 2.2.0-dev.1`. Kanał `prerelease` bierze najwyższą wersję, więc urządzenie w pierścieniu zostaje na edge [4]. Urządzenie z `2.1.0-dev.N` (10 funkcji) dostanie `2.1.0` (7 funkcji) tylko wtedy, gdy `2.1.0` jest najwyższą wersją. Wtedy traci 3 funkcje do następnego `-dev`.

**Pułapka kanału.** Pierścień wymaga najpierw wydania z backlog-31 [5] (§1.2, §5).

**Pułapka konfiguracji.** Config z polem wyciętej funkcji jest błędny dla wersji stabilnej [6], a supervisor zapisze ją jako odrzuconą (`src/MediaStation.Core/Supervise/SupervisorRun.cs:309 (ConfigErrors) @ 0775b41`; §5).

### e) Inne

- **Pociąg wydań (release train):** stały termin, a funkcja, która nie zdąży, czeka na następne wydanie [26]. To jest rytm, nie metoda selekcji. Razem z a1 daje stały "dzień wydania". Użyty samodzielnie, działa jak d1.
- **Branch by Abstraction:** druga implementacja na `trunk`, wyłączona do przełączenia [25]. To wariant b dla długich zmian.
- **GitLab Flow, gałęzie środowisk:** `main` wchodzi do `production` w całości, gdy jest gotowy [21]. Nie wybiera funkcji.
- **Microsoft Release Flow:** gałąź wydania z całego `main`, poprawki najpierw w `main`, potem cherry-pick; funkcje bez gotowości ukrywają flagi [20]. To kombinacja a1 (bez revertów) i b.

## 4. Macierz decyzji

Skala 1–5 (5 = najlepiej). Suma = Σ waga × ocena, maksimum 70. Użytkownik może zmienić wagi i oceny. Oceny K to szacunek autora na podstawie §3, nie pomiar. d2 = a1. Opcja e nie ma oceny, bo to rytm albo technika, nie metoda selekcji.

| Kryterium (waga) | a1 revert | a2 cherry-pick | b flagi | c przed `master` | d1 awans prefiksu |
|---|---|---|---|---|---|
| H1 dowolny podzbiór | tak | tak | częściowo | tylko cała epika | **nie** |
| H2 odbiór nie blokuje merge'y | tak | tak | tak | **nie** | tak |
| K1 tylko zaakceptowany kod (3) | 4 | 4 | 2 | 5 | 5 |
| K2 koszt na ticket (3) | 5 | 5 | 2 | 4 | 5 |
| K3 przepływ Leadów (3) | 5 | 5 | 3 | 1 | 5 |
| K4 koszt wdrożenia (2) | 4 | 4 | 3 | 1 | 5 |
| K5 ryzyko w dniu wydania (2) | 3 | 2 | 4 | 3 | 5 |
| K6 konfiguracja i Updater (1) | 3 | 3 | 2 | 5 | 4 |
| **Suma** | **59** | **57** | **37** | **43** | 69 (odpada na H1) |

- **Wybór:** a1 z kanałami (d2). Zwycięża nad a2 tylko w K5: revert z `master` zachowuje bramkę i testy z `master`, a liczba operacji to liczba funkcji bez akceptacji.
- **Drugi:** a2. Wygrywa w warunkach z §3 a2.
- **Najmocniejszy argument przeciw a1:** wydana paczka (po revertach) nie jest paczką, którą sprawdzono na `master`. Revert może zepsuć zaakceptowaną funkcję tak, że testy tego nie widzą. Zabezpieczenie: `rc` i szybki odbiór listy funkcji na UM760 przed tagiem stabilnym.
- **Najtańsza droga odwrotu:** cała metoda jest poza kodem aplikacji (skrypty, skille, dokumentacja). W każdym dniu można wrócić do "tag na `master`".
- **Odpadają:** d1 (łamie H1) i c (łamie H2). d1 zostaje jako szybka ścieżka: tag na `master`, gdy manifest nie ma funkcji bez akceptacji (§6.1, krok 2). b zostaje w rankingu, ale łamie H1 dla zmian, których flaga nie wyłączy (§3 b).
- Odśwież raport po dwóch kwartałach, po zmianie przepływu Leadów albo po 2027-01-01 dla faktów o kodzie (§9).

## 5. Spostrzeżenia łączone

- **Problem selekcji jest mały w praktyce.** Od `v0.2.0` tylko 4 z 31 merge'y zmieniają produkt [9]. Flagi kosztują przy każdym tickecie produktu; revert kosztuje tylko w dniu wydania i tylko dla funkcji bez akceptacji. To przesuwa wybór na a1.
- **Ścisła konfiguracja i "wersja się nie cofa" tworzą razem pułapkę** dla każdej opcji, która wycina funkcję zmieniającą schemat konfiguracji. Urządzenie, które zapisało nowe pole w configu, dostaje wydanie bez tej funkcji. Ścisły odczyt odrzuca nieznane pole [6], a Updater nie cofa wersji [4]. W oknie: backlog-30 zmienia `apps.json` (`AppsConfig.cs`), backlog-31 dodaje pole `update.channel` [5][6]. Zasada: wycięcie takiej funkcji wymaga kontroli prawdziwego configu urządzenia na buildzie `rc`.
- **Pierścień testowy zależy od ticketu bez akceptacji.** Kanał `prerelease` to backlog-31 [5]. Pierwsze wydanie selektywne powinno zawierać backlog-31, jeśli przejdzie odbiór.
- **GitHub "latest" liczy datę commita, nie SemVer** [24]. Z gałęziami wydań to ryzyko: łatka starej linii może stać się "latest", a tag stabilny na starszym commicie `master` może nie zostać "latest". Zasada: jedna linia stabilna naraz i jawne `make_latest` dla wydania stabilnego.
- **Jednostka odbioru (epika) i jednostka wydania (ticket) są różne** [11][13]. Bez werdyktu per ticket nie ma "7 z 10", jest tylko "epika przyjęta albo nie".

## 6. Rekomendacja

**Wybór: a1 z kanałami (d2).** Pewność: wysoka dla faktów o repo [1]–[13] (zweryfikowane w kodzie) i dla wzorców [14][24] (zweryfikowane dosłownie). [19][20] mają pewność wysoką, bez weryfikacji dosłownej. Koszt w ticketach i oceny w macierzy to szacunek autora.

### 6.1 Minimalny proces w dniu wydania

1. Na `master`: `release-manifest -From v2.0.0 -To master`. Wynik: lista merge'y produktu, MED-n, werdykt, zależności, wynik próbnego revertu.
2. Gdy każdy merge produktu ma `accepted`: tag `v2.1.0` na tym commicie `master` i koniec.
3. W innym przypadku: `cut-release -Version 2.1 -At <sha> -Exclude MED-a,MED-b,MED-c`. Skrypt tworzy `release/2.1`, cofa wskazane merge'e (bez plików procesu) i robi commit z listą MED-n.
4. Uruchom bramkę lokalnie (`tools/run-gates.ps1`). Wypchnij `release/2.1`. `ci.yml` uruchomi bramkę.
5. Daj tag `v2.1.0-rc.1` na `release/2.1`. Zainstaluj kandydata na UM760. Zrób szybki odbiór (`fp-acceptance`, tryb szybki): sprawdź listę 7 funkcji i prawdziwy `config\` urządzenia.
6. Daj tag `v2.1.0` na tym samym commicie, z jawnym `make_latest`. Notatki wydania pochodzą z manifestu.
7. Zapisz manifest w repo (np. `_bmad-output/releases/2.1.0.md`).

Po wydaniu:
- Poprawka do `2.1.x`: ticket na `master`, potem `git cherry-pick -m 1 <merge>` na `release/2.1`, tag `v2.1.1` [19][20].
- Następne wydanie: nowa gałąź z `master`. `release/2.1` nigdy nie wchodzi do `master` [19][20].

### 6.2 Warunki wstępne

- **P1. Metadane merge'a.** Lead pisze trailery: `Ticket: <inicjatywa>/<epika>/<ref>` i `Tracker: MED-n`. Bez trailerów skrypt czyta temat merge'a (dwie formy) i pyta `tickets.py`. Ta metoda działa tylko dla aktywnej inicjatywy [8].
- **P2. Werdykt per ticket.** Plan odbioru kończy się tabelą `## Werdykty`: MED-n → `accepted`, `rejected` albo `not-tested`. Dziś werdykt ma epika albo wiersz scenariusza [11].
- **P3. Reguła ścieżek.** Werdyktu wymaga merge, który zmienia `src/**` albo `web/**` poza testami. Reszta (testy, `tools/`, `.github/`, `.agents/`, `_bmad*`) wchodzi bez odbioru, bo pilnuje jej bramka. Ta reguła wymaga zgody Program Leada albo użytkownika.
- **P4. Reguła zależności.** Funkcja wchodzi, gdy ma `accepted` i gdy każda funkcja, od której zależy, też wchodzi (domknięcie przechodnie). Źródła zależności: `after` w drzewie, wspólne pliki, konflikt próbnego revertu, czerwona bramka. Sprzężenie tylko tekstowe (jak backlog-30 ↔ backlog-31 w pliku testu [10]) rozwiązuje agent. Zależność semantyczna: funkcja czeka albo użytkownik przyjmuje obie.
- **P5. Kierunek gałęzi.** `release/*` nigdy nie wchodzi do `master`. Poprawka zawsze zaczyna się na `master` [19][20].
- **P6. Jedna linia stabilna naraz** i jawne `make_latest` [24].
- **P7. Kontrola configu.** Build `rc` czyta prawdziwy `config\` urządzenia bez błędu, zanim powstanie tag stabilny [6].
- **P8. Remote.** Lokalny `master` nie jest wypychany po każdym merge'u (`tools/ensure-worktree-base.ps1:8-9 (origin/master) @ 0775b41`). Gałąź `release/*` i tag muszą być na `origin`; `gh release create --verify-tag` wymaga tagu na remote [1].

### 6.3 Szkic zmian w repo i procesie

- `.agents/skills/fp-lead-core/references/ticket-builds.md`, sekcja merge (ticket 1).
- `.agents/skills/fp-acceptance` (ticket 2).
- `tools/release-manifest.ps1`, nowy (tickety 3–4).
- `tools/cut-release.ps1`, nowy, z `-SelfTest` na repo w `%TEMP%` jak `tools/ensure-worktree-base.ps1` (ticket 5).
- `.github/workflows/release.yml` (ticket 6).
- `docs/release.md` (ticket 7).
- Kod aplikacji: bez zmian.

### 6.4 Szkic ticketów (jedna epika, około 8–10)

1. **Trailery `Ticket:` i `Tracker:` w merge'u ticketu.** Epic i Backlog Lead piszą je w każdym `git merge --no-ff`.
2. **Werdykt per ticket w planie odbioru.** `fp-acceptance` zapisuje `accepted`, `rejected` albo `not-tested` dla każdego MED-n.
3. **Tracer `tools/release-manifest.ps1`.** Lista merge'y od tagu, podział produkt/infrastruktura, ticket, MED-n i werdykt.
4. **Zależności w manifeście.** `after` z drzewa, wspólne pliki i próbny revert przez `git merge-tree`, z regułą domknięcia.
5. **`tools/cut-release.ps1` z `-SelfTest`.** Gałąź `release/x.y` z commita `master` i reverty bez plików procesu.
6. **`release.yml`: gałąź tagu i `make_latest`.** Tag poza `master` i `release/*` zatrzymuje workflow; wydanie stabilne jest jawnie "latest".
7. **`docs/release.md`: schemat wersji i dzień wydania.** `-dev.N` z `master`, `-rc.N` z `release/*`, wydanie stabilne, poprawki "upstream first".
8. **Kontrola configu kandydata.** Build `rc` sprawdza prawdziwy katalog `config\` urządzenia (najpierw sprawdzić, czy wystarcza istniejący tryb `--smoke`).
9. (Opcjonalnie) **Pierścień `prerelease` na UM760.** Tagi `-dev.N` z `master` na żądanie; wymaga wydania z backlog-31.
10. (Opcjonalnie) **Krok wydania w skillu Leada albo skill `fp-release`.** Agent prowadzi dzień wydania według 6.1.

## 7. Czego nie ustalono

**Pytania do użytkownika**
- **Kto używa wersji stabilnej.** Jeśli jedyną instalacją jest UM760 w pierścieniu, selekcja dotyczy tylko innych instalacji. Repo tego nie mówi.
- **Reguła ścieżek P3** (§6.2). Ta analiza ją proponuje; decyzja nie jest jej.

**Do sprawdzenia w ticketach (§6.4)**
- **Gdzie zapisać werdykt per ticket (ticket 2).** Nie sprawdzono, czy `tickets.py` przyjmie nowy klucz w `tickets.toml` (format BMad upstream, `.agents/skills/bmad-agent-po/assets/tickets-template.toml`). Bezpieczniej: plan odbioru.
- **Mapa pokrycia po revercie (ticket 5).** Nie sprawdzono, czy krok `coverage-map` bramki (`tools/run-gates.ps1:858-864 (coverage-map) @ 0775b41`) i inwentarz testów przechodzą, gdy revert usuwa testy funkcji. Sprawdzić próbą na `release/*` w repo scratch.
- **`make_latest` w `gh` (ticket 6).** API ma `make_latest` [24]. Nie sprawdzono, którą flagą `gh release create` to ustawia.
- **Kontrola configu (ticket 8).** Analizator B nie przeczytał reguł `CheckApps`/`CheckInput` (`src/MediaStation.Core/Config/ConfigValidation.cs:251-582 (CheckApps) @ 0775b41`). Nie sprawdzono też, czy tryb `--smoke` sam waliduje config.
- **Czas bramki na gałęzi wydania (ticket 5).** Nie zmierzono. Live checks są wyłączone, a ta analiza nie uruchamiała bramki.

**Ograniczenia dowodów**
- **Zależności semantyczne.** Żadne narzędzie w repo ich nie wykrywa. Bramka łapie tylko kompilację i testy.
- **GitLab Flow "upstream first".** Jest tylko streszczenie wyszukiwarki starej dokumentacji; strona źródłowa była niedostępna (digest `web-release-patterns-r1-1.md`, pkt 14). Ten dokument opiera "upstream first" na [19] i [20].
- **Dowody spoza firewalla.** Digest `lead-history-and-process.md` napisała sesja, która znała pytanie. Fakty w nim to wyniki komend z nazwą komendy.
- **[15], [16], [18]–[23], [25]** mają pewność ze streszczenia strony, bez weryfikacji dosłownej.

## 8. Źródła

Repozytorium: commit `0775b41`, czytane przez `git show`/`git log` na ALDER, dostęp 2026-12-04. Sieć: dostęp 2026-12-04.

| # | Twierdzenie | Źródło | Data publikacji | Dostęp | Pewność |
|---|---|---|---|---|---|
| [1] | Wydanie tylko od tagu `v*`, wersja tylko z tagu, bramka przed paczką | [`.github/workflows/release.yml`](../../.github/workflows/release.yml) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [2] | `--prerelease`, gdy wersja ma `-` | [`.github/workflows/release.yml`](../../.github/workflows/release.yml) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [3] | `ci.yml`: push na każdą gałąź i każdy PR | [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [4] | Kanały Updatera, `Choose`, `notNewer` | [`src/MediaStation.App/Update/Updater.cs`](../../src/MediaStation.App/Update/Updater.cs), [`src/MediaStation.Core/Update/UpdateOffer.cs`](../../src/MediaStation.Core/Update/UpdateOffer.cs) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [5] | `update.channel` od backlog-31 (`a7d51fe`); brak w `v0.2.0` | [`src/MediaStation.Core/Config/Settings.cs`](../../src/MediaStation.Core/Config/Settings.cs) (link: stan `0775b41`; stan `v0.2.0` przez `git show v0.2.0:src/MediaStation.Core/Config/Settings.cs`) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [6] | Ścisły odczyt configu, brak wersji i migracji | [`src/MediaStation.Core/Config/ConfigValidation.cs`](../../src/MediaStation.Core/Config/ConfigValidation.cs) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [7] | Brak mechanizmu feature flag | [`git grep` w `src`, `web`; digest analizatora B](digests/analyzer-config-and-switches.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [8] | Temat merge'a ma tylko ref ticketu | [`git log --first-parent --merges v0.2.0..0775b41`; digest lead](digests/lead-history-and-process.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [9] | 4 z 31 merge'y zmieniają produkt | [`git diff --name-only M^1 M`; digest lead](digests/lead-history-and-process.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [10] | Symulacja revert i cherry-pick (`git merge-tree`) | [digest lead](digests/lead-history-and-process.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [11] | `v0.2.0` zawiera tickety z planu odbioru `in-progress` | [`_bmad-output/backlog/backlog-2026-12-01-acceptance.md`](../backlog/backlog-2026-12-01-acceptance.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [12] | Merge Leada: bramka, `--no-ff`, usunięcie gałęzi, brak formatu wiadomości | [`.agents/skills/fp-lead-core/references/ticket-builds.md`](../../.agents/skills/fp-lead-core/references/ticket-builds.md) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [13] | Odbiór `headless` domyślnie od 2026-12-02 | [`_bmad/custom/fp-lead-core.toml`](../../_bmad/custom/fp-lead-core.toml) | 2026-12 | 2026-12-04 | wysoka (zweryfikowane) |
| [14] | Revert merge'a cofa dane, nie historię; ponowny merge wymaga revertu reverta | [git project, howto revert-a-faulty-merge](https://raw.githubusercontent.com/git/git/master/Documentation/howto/revert-a-faulty-merge.adoc) | 2008-12-19 | 2026-12-04 | wysoka (zweryfikowane dosłownie) |
| [15] | `cherry-pick -m <n>` dla merge'a; zatrzymanie na konflikcie | [git project, git-cherry-pick](https://git-scm.com/docs/git-cherry-pick) | bez daty (aktualna) | 2026-12-04 | wysoka |
| [16] | Cherry-pick tworzy kopie z nowym SHA | [GitLab Docs, cherry-pick](https://docs.gitlab.com/topics/git/cherry_pick/) | bez daty | 2026-12-04 | średnio-wysoka |
| [17] | Release toggle: przejściowy, tydzień–dwa; "latent code"; koszt utrzymania | [Pete Hodgson, martinfowler.com](https://martinfowler.com/articles/feature-toggles.html) | 2017-10-09 | 2026-12-04 | wysoka (zweryfikowane dosłownie) |
| [18] | Flagi bywają zapomniane; data przeglądu; CI dla permutacji | [trunkbaseddevelopment.com, feature flags](https://trunkbaseddevelopment.com/feature-flags/) | bez daty (stopka 2017–2026) | 2026-12-04 | średnio-wysoka |
| [19] | Gałąź wydania "just in time", poprawka na `trunk`, potem cherry-pick; bez merge'a z powrotem | [trunkbaseddevelopment.com, branch for release](https://trunkbaseddevelopment.com/branch-for-release/) | bez daty | 2026-12-04 | wysoka |
| [20] | Release Flow: gałąź z `main`, poprawki najpierw w `main`, flagi dla ekspozycji | [Microsoft Learn, How Microsoft develops with DevOps](https://learn.microsoft.com/en-us/devops/develop/how-microsoft-develops-devops) | 2022-07-18 | 2026-12-04 | wysoka |
| [21] | GitLab Flow: gałęzie środowisk, `main` do `production` w całości | [GitLab, What is GitLab Flow](https://about.gitlab.com/topics/version-control/what-is-gitlab-flow/) | bez daty | 2026-12-04 | średnia |
| [22] | Merge queue: FIFO, poprawność techniczna | [GitHub Docs, managing a merge queue](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/configuring-pull-request-merges/managing-a-merge-queue) | bez daty (aktualna) | 2026-12-04 | średnio-wysoka |
| [23] | SemVer 2.0.0: porządek wersji prerelease | [semver.org, SemVer 2.0.0](https://semver.org/) | bez daty | 2026-12-04 | wysoka |
| [24] | `releases/latest` po `created_at` (data commita); `make_latest` | [GitHub Docs, REST releases](https://docs.github.com/en/rest/releases/releases) | bez daty (aktualna) | 2026-12-04 | wysoka (zweryfikowane dosłownie) |
| [25] | Branch by Abstraction | [trunkbaseddevelopment.com, branch by abstraction](https://trunkbaseddevelopment.com/branch-by-abstraction/) | bez daty | 2026-12-04 | średnio-wysoka |
| [26] | Pociąg wydań: stały termin, spóźniona funkcja czeka | [The Rust Programming Language, Appendix G](https://doc.rust-lang.org/book/appendix-07-nightly-rust.html) | bez daty | 2026-12-04 | wysoka (zweryfikowane dosłownie) |

## 9. Mapa starzenia

Wynik `recon_kit.py staleness` (okna w miesiącach: `api-behaviour` 1, `version-semantics` 12, `pattern` 24, `failure-account` 24; fakty o repo mają klasę `api-behaviour` albo `pattern`).

| Twierdzenia | Klasa | Sprawdzić ponownie | Uwaga |
|---|---|---|---|
| [1]–[7], [15], [22], [24] | `api-behaviour` | 2027-01-01 | fakty o kodzie przy `0775b41` i zachowanie API; zmienia je każdy merge do `release.yml`, Updatera albo configu |
| [23] | `version-semantics` | 2027-01-01 | SemVer 2.0.0 |
| [8]–[13] | `pattern` (historia repo, proces Leadów) | 2028-12-01 | proces zmienia się szybciej niż okno; sprawdź przy każdej zmianie `fp-lead-core` |
| [16], [18], [19], [21], [25], [26] | `pattern` / `failure-account` | 2028-01-01 – 2028-12-01 | |
| [14], [17], [20] | `pattern` | **stale wg daty publikacji**; termin sprawdzenia minął: [14] 2010-12-01, [17] 2019-10-01, [20] 2024-07-01 | źródła kanoniczne; treść zweryfikowana na stronie 2026-12-04 ([14], [17] dosłownie) |

Najwcześniejsza data ponownego sprawdzenia dla twierdzeń nie-stale: **2027-01-01**. `anchors` uruchomione później bez `--at` pokaże, które cytowane pliki zmieniły się od `0775b41`.

## 10. Decyzje użytkownika (2026-12-05)

- Rekomendacja a1 z §6 przyjęta. Użytkownik, 2026-12-05.
  - Gałąź `release/x.y` powstaje z `master` w dniu wydania.
  - Revert merge'y ticketów bez werdyktu `accepted`.
  - `master` zostaje edge.
- Reguła ścieżek P3 przyjęta. Użytkownik, 2026-12-05.
- Kto używa wersji stabilnej (§7): przyszli użytkownicy, po upublicznieniu aplikacji. Użytkownik, 2026-12-05.
  - Dziś jedyna instancja działa na kanale `release`.
  - Kanał `prerelease` służy testom.
- Wdrożenie. Program lead, auto, 2026-12-05.
  - Tickety 1–5 i 7 szkicu §6.4 idą do Process Leada (skille i skrypty Leadów).
  - Tickety 6 i 8 idą do backlogu (workflow `release.yml`, kontrola configu).
  - Tickety 9 i 10 są pominięte do osobnej prośby użytkownika.
