---
title: 'Tag publikuje wydanie także w publicznym repo z wydaniami'
type: feature
ticket: '1'
created: '2026-12-26'
status: built
baseline_revision: 'e7abe5146001e54846b8e33e6bec82401dd98d82'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - .github/workflows/release.yml
  - docs/release.md
  - tools/package.ps1
warnings: []
deferred:
  - summary: >-
      Kopia docs/user nie sprawdza linków do repo z kodem.
    evidence: |-
      Reguła „bez linków do kodu” w bilecie dotyczy opisu wydania, a treść docs/user jest poza biletem. Dziś folderu docs/user nie ma. Link w przyszłej stronie dałby po kroku 9 z AD-33 błąd 404. Właściciel treści: epic-dokumentacja-uzytkownika.
    location: >-
      tools/publish-release.ps1
    severity: low
  - summary: >-
      DW-NEW-5.1-1: stabilna poprawka starszej linii po nowszym wydaniu cofa publiczną dokumentację do starszej wersji.
    evidence: |-
      E05-REQ-06 każe kopiować docs/user przy każdym wydaniu stabilnym, a docs/release.md pozwala na poprawki zamkniętej linii. Skrypt tak robi. Czy poprawka starszej linii ma kopiować dokumentację, to pytanie o wymaganie (AD-33). Flaga --latest dla takiej poprawki działa tak samo jak przed tym biletem.
    location: >-
      tools/publish-release.ps1
    severity: medium
  - summary: >-
      Przy prywatnym repo z kodem skrypt nie sprawdza, czy tag v<wersja> jest w repo z kodem.
    evidence: |-
      --verify-tag dostaje tylko repo z kodem, a ono nie jest wtedy celem. W workflow tag istnieje, bo uruchamia bieg. Chodzi o bieg lokalny, który opisuje bilet 5.2.
    location: >-
      tools/publish-release.ps1
    severity: low
  - summary: >-
      DW-NEW-5.1-2: strona docs/user, która staje się folderem (albo odwrotnie), może zepsuć drzewo w repo z wydaniami.
    evidence: |-
      Skrypt wysyła do jednego żądania nową ścieżkę i sha null dla starej ścieżki nad nią albo pod nią. Zachowania API GitHub dla takiej pary nie da się sprawdzić bez prawdziwego wywołania. Sprawę rozstrzyga jedno żądanie git/trees na repo testowym.
    location: >-
      tools/publish-release.ps1:148
    severity: medium (unverified)
  - summary: >-
      DW-NEW-5.1-4: sekret RELEASES_TOKEN trafia do joba, w którym biegł kod z npm i NuGet.
    evidence: |-
      Sekret jest w env jednego kroku, ale wcześniejsze kroki tego joba wykonują obcy kod (npm ci, testy, budowa). Taki kod może podstawić własne gh albo zmienić skrypt. Naprawa to osobny job na czystym runnerze, więc zmienia kształt workflowu (AD-20, AD-33).
    location: >-
      .github/workflows/release.yml
    severity: medium
  - summary: >-
      DW-NEW-5.1-3: test katalogu Moonlight o czasie odpowiedzi jest czerwony pod obciążeniem.
    evidence: |-
      Trzy bramki etapu dev były czerwone tylko na tym teście (13,3 s, 6,1 s, 11,6 s przy limicie 5 s). Plan jest źródłem: Implementation Notes. DW-624 na master opisuje ten sam test.
    location: >-
      tests/MediaStation.Core.Tests/MoonlightCatalogTests.cs:136
    severity: medium
  - summary: >-
      DW-NEW-5.1-5: pierwsza kopia dużej dokumentacji może przekroczyć limit zapisów GitHuba.
    evidence: |-
      GitHub pozwala na około 80 zapisów na minutę i 500 na godzinę. Skrypt wysyła zmienione pliki bez przerw i bez ponowień.
    location: >-
      tools/publish-release.ps1
    severity: low
---

<intent-contract>

## Intent

**Traces:** E05-REQ-01, E05-REQ-02, E05-REQ-03, E05-REQ-04, E05-REQ-05, E05-REQ-06, INV-6, INV-8, INV-9, OKR-5

**Problem:** Workflow wydania publikuje tylko w repo z kodem, z opisem z `--generate-notes`, a paczka ma pliki `.pdb`. Bez publikacji w drugim, publicznym repo nie można zamknąć repo z kodem.

**Approach:** Nowy skrypt `tools/publish-release.ps1` publikuje zamkniętą listę plików do jednego albo dwóch repo: najpierw szkice we wszystkich, potem widoczność. `release.yml` tylko go woła. `package.ps1` usuwa symbole, a `check-release-package.ps1` odrzuca paczkę z symbolami albo źródłami.

## Boundaries & Constraints

**Always:**
- INV-6: wydanie nigdy nie wychodzi, gdy domyślnego `update.repo` z kodu nie ma wśród repo docelowych.
- INV-8: bez zmian zostają nazwy zip i `.sha256`, sprawdzenie tagu na `master` albo `release/**`, bramka przed paczką i reguła, że `releases/latest` wskazuje tylko wydanie stabilne.
- INV-9: skrypt nie zmienia widoczności żadnego repo. Repo z kodem dostaje wydania, dopóki jest publiczne.
- Nazwa repo z wydaniami to tylko wartość `RELEASES_REPO`. Nie ma jej w kodzie, w skrypcie ani w testach jako stałej produktu.
- `RELEASES_TOKEN` żyje tylko w env kroku publikacji. Skrypt nie wypisuje go, nie zapisuje do pliku i nie daje go w argumentach. Dostają go tylko wywołania `gh` dla repo z wydaniami, przez `GH_TOKEN`.
- Każda kontrola idzie przed pierwszą zmianą na GitHubie. Każdy błąd `gh` kończy skrypt kodem 1.
- Testy wywołują tylko zaślepkę `gh`. Bramka i testy biegną z `NO_COLOR=1`.

**Never:**
- `git push`, tag, prawdziwe `gh`, zmiana na GitHubie, live check, aplikacja, Edge z oknem, konto Netflix.
- `ci.yml`, `tools/run-gates.ps1`, nowy krok bramki, nowy czysty check, pominięcie bramki w `release.yml`, opis publikacji lokalnej (bilet 5.2).
- `Settings.cs`, Updater, przykładowy config, nowy adres domyślny (bilet 5.3).
- Budowa instalatora i `MediaStation-Setup.exe` (epic-instalator); treść `docs/user/` (epic-dokumentacja-uzytkownika).
- `--generate-notes`, `--clobber`, `gh release upload`, automatyczne usuwanie szkiców, zmiana DW-616.

## I/O & Edge-Case Matrix

`KOD` to repo z kodem, `WYD` to repo z `RELEASES_REPO`. „Brak publikacji” znaczy: w dzienniku zaślepki nie ma żadnego wywołania, które zmienia GitHub.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E05-REQ-01 | Dwa repo | Zmienna i sekret, `KOD` publiczne, domyślny adres = `KOD`, `1.2.3` | Szkic w `KOD`, szkic w `WYD`, potem widoczne `KOD`, widoczne `WYD`; oba z `--latest` | brak |
| E05-REQ-01 | Repo z kodem prywatne | Jak wyżej, `KOD` prywatne, domyślny adres = `WYD` | Szkic i wydanie tylko w `WYD` | brak |
| E05-REQ-01 | Wersja testowa | `1.2.3-rc.1`, dwa repo | `--prerelease` w obu repo, nigdzie `--latest` | brak |
| E05-REQ-02 | Bez ustawień | Brak zmiennej i sekretu (też pusty tekst) | Tylko `KOD`; brak pytania o widoczność | brak |
| E05-REQ-02 | Połowa ustawień | Tylko zmienna albo tylko sekret | Brak publikacji | Kod 1, nazwa brakującego elementu |
| E05-REQ-02 | Zła zmienna | `RELEASES_REPO` nie ma formy `owner/name` albo wskazuje `KOD` (bez względu na wielkość liter) | Brak publikacji | Kod 1, nazwa zmiennej |
| E05-REQ-03 | Adres spoza listy | Domyślny adres nie jest w repo docelowych; też gdy nie ma ustawień | Brak publikacji | Kod 1, adres i lista repo |
| E05-REQ-03 | Adres nieczytelny | `Settings.cs` nie ma dokładnie jednej linii z domyślnym `Repo` | Brak publikacji | Kod 1 |
| E05-REQ-04 | Błąd w drugim repo | `gh release create` dla `WYD` kończy się błędem | Zero `gh release edit`; żadne wydanie nie jest widoczne | Kod 1, lista repo ze szkicem, odesłanie do `docs/release.md` |
| E05-REQ-04 | Wydanie już jest | `KOD` albo `WYD` ma wydanie albo szkic tego tagu, też na drugiej stronie listy | Brak publikacji w obu repo | Kod 1, nazwa repo |
| E05-REQ-04 | Puste repo | `WYD` nie ma commita | Brak publikacji | Kod 1, potrzebny co najmniej jeden commit |
| E05-REQ-04 | Błąd przy widoczności | `gh release edit` dla `WYD` zawodzi po widocznym `KOD` | Reszta kroków nie biegnie | Kod 1, które repo ma wydanie widoczne, a które szkic |
| E05-REQ-05 | Zamknięta lista | Folder ma też `publish-1.2.3/`, `notes.pdb`, `MediaStation-Setup.exe` | Wysłane tylko: zip, `.sha256`, `MediaStation-Setup.exe` | brak |
| E05-REQ-05 | Brak instalatora | Folder ma tylko zip i `.sha256` | Wysłane dwa pliki | brak |
| E05-REQ-05 | Brak pliku | Nie ma zip albo `.sha256` | Brak publikacji | Kod 1, nazwa pliku |
| E05-REQ-05 | Zły opis | Brak `docs/release-notes.md`, plik pusty albo z nazwą `KOD` | Brak publikacji | Kod 1, przyczyna |
| E05-REQ-05 | Czysta paczka | Wpisy zip z `.pdb`, `.map` albo plikiem źródłowym | `STEP 3 FAIL` | Kod 1, nazwa wpisu |
| E05-REQ-06 | Stabilne z dokumentacją | `docs/user/` ma pliki w git; `WYD` ma tam stary plik i własny README | Jeden commit w `WYD`: pliki skopiowane bajt w bajt, stary plik usunięty, README bez zmian | brak |
| E05-REQ-06 | Bez kopii | Wersja testowa; brak plików w `docs/user/`; brak `WYD`; dokumentacja już taka sama | Brak zmiany gałęzi w `WYD` | brak |
| E05-REQ-06 | Błąd kopii | Błąd przed widocznością (blob, tree, commit) | Zero `gh release edit` | Kod 1 |
| E05-REQ-06 | Błąd ostatniego kroku | Zmiana gałęzi zawodzi po publikacji | Wydania zostają widoczne | Kod 1; tekst mówi, że wydania są, a dokumentacji nie ma, i podaje SHA commita |

</intent-contract>

## Code Map

- `.github/workflows/release.yml` -- ostatni krok „Publish the GitHub Release” (l. 116–126) ma własne `gh release create ... --generate-notes`. Zastąp go wywołaniem skryptu. Nagłówek (l. 1–5) opisuje jedno repo. Reszta kroków bez zmian; jest ich 11.
- `tools/publish-release.ps1` -- NOWY. Wzór stylu: `tools/package.ps1` (nagłówek pomocy, `Stop-Package` z jednym zdaniem na stderr i kodem 1).
- `tools/package.ps1` -- l. 63–70 publish i asercje, l. 86 zip z całego `$publishDir`. Usuń symbole między asercjami a otwarciem zip. `ReleaseWorkflowTests` (l. 1063–1137) pilnuje tekstu tego pliku: `EnumerateFiles($publishDir`, brak `Get-ChildItem -LiteralPath $publishDir`, kolejność asercji i zip.
- `tools/check-release-package.ps1` -- `Get-ZipEntryProblems` (l. 103), krok 3 (l. 244–248), przypadki `entries:` (l. 350–355), `New-FakeIo` i `Assert-Steps` (l. 361–411). Nagłówek podaje liczbę przypadków kroków 2 i 3 („seventeen”).
- `tools/coverage-map.json` -- pozycja `check-release-package#3` (l. 29–37) wymienia przypadki po nazwie. Plik jest w ASCII, bez BOM.
- `src/MediaStation.Core/Config/Settings.cs:47` -- `public string Repo { get; init; } = "fpiechowski/mediastation";`. Tylko odczyt.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguły jako funkcje na tekście (`Rules`, `Break`, `Expect`), pomocniki `WriteStepScript`, `RunnerArguments`, `RunProcess`, `Git`, `DeleteDirectory`. Do zmiany: `LatestLine`, reguła `Latest`, wiersze `stable-no-latest`, `latest-on-suffix`, `latest-false`, test `The_publish_step_has_both_assets...`, test z zaślepką `gh.cmd` (l. 389–450), `OrderProblems` (szuka `gh release`), `No_script_holds_an_expression_and_no_secret_is_read`, `The_publish_never_overwrites...`.
- `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- wzór testu prawdziwego skryptu na kopii w folderze tymczasowym.
- `docs/release.md` -- l. 3–5, 124, 162, 194–195, 201–237, 373–379 opisują stary krok publikacji.
- Dowód stanu paczki (odczyt 2026-12-26, ALDER, `MediaStation-0.4.0-win-x64.zip`): ma `MediaStation.pdb` i `MediaStation.Core.pdb`, zero `.map`, zero plików źródłowych. Bundle JS nie mają `sourceMappingURL`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/publish-release.ps1`, `tests/MediaStation.Core.Tests/PublishReleaseScriptTests.cs`, `docs/release-notes.md` -- pierwszy cienki przebieg: skrypt bez ustawień publikuje w jednym repo (kontrole, szkic, widoczność), a test biegnie z zaślepką `gh`. `docs/release-notes.md` po angielsku, prawdziwy dla każdej wersji, bez linków do kodu -- najcieńsza droga przez skrypt i test
- [x] `tools/publish-release.ps1` -- dodaj ustawienia, dwa repo i tokeny, kontrolę adresu, kontrolę istniejących wydań, zamkniętą listę, wszystkie szkice przed pierwszą widocznością i kopię `docs/user/**` (Design Notes) -- E05-REQ-01 do 06
- [x] `.github/workflows/release.yml` -- krok publikacji woła skrypt (Design Notes); popraw nagłówek i komentarz kroku -- E05-REQ-01, 02
- [x] `tests/MediaStation.Core.Tests/PublishReleaseScriptTests.cs` -- pokryj każdy wiersz macierzy E05-REQ-01 do 04, 05 (lista, brak pliku, opis) i 06. Test bierze `run` prawdziwego kroku z `release.yml`. Sprawdza pełną kolejność wywołań, token każdego wywołania i brak obu tokenów na stdout i stderr -- jedyny dowód dla drogi, która nie biegnie w teście
- [x] `tools/package.ps1` -- usuń z folderu publikacji pliki `.pdb` i `.map` przed zip; popraw nagłówek -- czysta paczka
- [x] `tools/check-release-package.ps1` -- dodaj czystą funkcję `Get-ZipForbiddenEntryProblems -Names` z listą rozszerzeń w środku i wołaj ją w kroku 3. Dodaj przypadki self-testu: `.pdb`, `.map` (wielkie litery), plik źródłowy, czysta lista, oraz `steps:` z `.pdb`, który daje kod 1 i nazwę wpisu -- test paczki
- [x] `tools/coverage-map.json` -- dopisz nowe przypadki `entries:` do `check-release-package#3` -- mapa wymienia dowody kroku
- [x] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- regułę `Latest` zastąp regułą `Publish` (dokładny `run`, dokładne klucze i env kroku, `secrets.` i `vars.` tylko tam, brak `env` na poziomie workflow i joba, brak `gh` w innych krokach). `Order` odrzuca krok spoza listy 11 kroków. Usuń test z `gh.cmd` i stare wiersze. Dodaj zepsute kopie: dodatkowy przełącznik, brak linii kodu wyjścia, `continue-on-error`, sekret w innym kroku, sekret w env joba, stała nazwa repo zamiast `vars.`, własne `gh release create`, krok spoza listy -- lista dozwolonych elementów (AD-20)
- [x] `docs/release.md` -- opisz dwa repo i ustawienia, nowy krok 7, zamkniętą listę, `docs/release-notes.md` (popraw przed tagiem), kopię `docs/user/`, sekcję „Clean up after an interrupted publication” (stan po błędzie, usunięcie szkiców i wydania w każdym repo, tag w każdym repo, dokończenie widoczności, ponowny bieg). Popraw wszystkie wzmianki o `--generate-notes` i starym `gh release create` -- E05-REQ-04 „Sprzątanie”

**Acceptance Criteria:**
- E05-REQ-01, E05-REQ-04: WHEN krok publikacji z `release.yml` biegnie z dwoma repo, the system shall utworzyć szkice ze wszystkimi plikami w obu repo przed pierwszym wywołaniem, które pokazuje wydanie.
- E05-REQ-01: WHEN skrypt woła `gh` dla repo z wydaniami, the system shall dać temu wywołaniu `RELEASES_TOKEN`; każde inne wywołanie shall dostać token repo z kodem.
- E05-REQ-02, INV-8: IF workflow nie ma ani zmiennej, ani sekretu, THEN the system shall opublikować zip i `.sha256` pod dzisiejszymi nazwami w repo z kodem, z dzisiejszym tytułem i flagą.
- E05-REQ-03, INV-6: WHEN test porównuje adres odczytany przez skrypt z `new UpdateSettings().Repo`, the system shall dać tę samą wartość.
- E05-REQ-05: The system shall wysłać opis z `docs/release-notes.md` bez `--generate-notes` w każdym repo.
- E05-REQ-05: WHEN `tools/package.ps1` zbuduje paczkę, the system shall dać zip bez `.pdb`, `.map` i plików źródłowych.
- E05-REQ-05: IF zip ma taki plik, THEN `tools/check-release-package.ps1` shall skończyć kodem 1 i podać nazwę wpisu.
- E05-REQ-04: The system shall opisać w `docs/release.md` sprzątanie w każdym repo po przerwanej publikacji.
- E05-REQ-01 do 06: IF kopia `release.yml` ma element spoza listy dozwolonych, THEN `ReleaseWorkflowTests` shall być czerwone.
- INV-9: The system shall nie mieć w skrypcie żadnego wywołania, które zmienia ustawienia albo widoczność repo.

## Implementation Notes

Etap dev, 2026-12-27, ran on ALDER (płyta B760 Pro RS/D4). Commit kodu `5e16d9a7`.

- Pliki: nowe `tools/publish-release.ps1`, `docs/release-notes.md`, `tests/MediaStation.Core.Tests/PublishReleaseScriptTests.cs`; zmienione `release.yml`, `tools/package.ps1`, `tools/check-release-package.ps1`, `tools/coverage-map.json`, `ReleaseWorkflowTests.cs`, `docs/release.md`.
- Decision (2026-12-27 (auto), Dev 5.1): skrypt wysyła zawartość `docs/user/` z blobów gita (`git cat-file blob`), nie z plików na dysku. Powód: checkout na Windows zamienia końce linii, a niezatwierdzona zmiana nie może wyjść.
- Decision (2026-12-27 (auto), Dev 5.1): skrypt usuwa `RELEASES_TOKEN` z env procesu na czas biegu i przywraca go na końcu. Żaden proces potomny (git, `gh` dla repo z kodem) go nie widzi.
- Reguła `Order` w `ReleaseWorkflowTests` pilnuje też listy kluczy workflowu, joba i każdego kroku. Pomocniki tej klasy są `internal`, bo używa ich `PublishReleaseScriptTests`.
- Zaślepka `gh.ps1` odpowiada na blob treścią bloba jako SHA, więc test widzi, którą treść dostała każda ścieżka.
- Pierwszy przebieg testów miał 4 czerwone z dwóch przyczyn po stronie testu (separator ścieżki w oczekiwanym argumencie; kontrola tekstu trafiała w nazwę grupy regex `repo` w skrypcie). Po poprawce 191 z 191.
- Bramka biegnie po poprawkach z przeglądu, na kodzie końcowym (zapis pod `## Auto Run Result`).

Zapis komend (kod jak w `5e16d9a7`):

| Komenda | Kod | Wynik |
|---------|-----|-------|
| `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(...)"` (z planu) | 0 | 191/191; log `%TEMP%\mediastation-briefs\5.1-dev-test-2.log`; pierwszy przebieg `5.1-dev-test-1.log` |
| `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` | 0 | `SELFTEST PASS: 42 cases` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` | 0 | `SELFTEST PASS: 42 cases` |
| `pwsh -NoProfile -File tools/package.ps1 -Version 0.0.0-test.51 -OutDir $env:TEMP\ms-pkg-5.1` | 0 | zip z 425 wpisami, zero `.pdb`; log `5.1-dev-package-1.log` |
| Reguła paczki na tym zip (funkcje z `check-release-package.ps1` przez parser) | 0 | 0 problemów wymaganych i 0 zakazanych; z dodanym `MediaStation.pdb` jeden problem z tą nazwą; `ms-pkg-5.1` usunięty |
| `git grep -n -e "generate-notes" -e "gh release create" -- .github docs tools/publish-release.ps1` | 0 | brak `--generate-notes`; `gh release create` tylko w skrypcie i w jego opisie w `docs/release.md` |
| `git diff --stat` | 0 | tylko pliki z listy zadań i plan |

Poprawki po przeglądzie (ten sam dzień, ALDER):

- Decision (2026-12-27 (auto), Dev 5.1): skrypt staje, gdy repo z wydaniami nie jest publiczne. Czyta je przy każdym biegu z oboma ustawieniami. Powód: aplikacja nie ma tokena (INV-6).
- Decision (2026-12-27 (auto), Dev 5.1): kopia dokumentacji bierze `git ls-tree -r HEAD`, nie indeks.
- Lista zakazanych rozszerzeń ma też `.cjs`, `.scss` i `.tsbuildinfo`.
- `docs/release.md` mówi, kiedy wystarczy ponowny bieg, a kiedy potrzebny jest nowy tag.

| Komenda po poprawkach | Kod | Wynik |
|-----------------------|-----|-------|
| `dotnet test` (ten sam filtr) | 0 | 194/194; log `%TEMP%\mediastation-briefs\5.1-dev-test-3.log` |
| `check-release-package.ps1 -SelfTest` w `pwsh` i w `powershell` | 0 | `SELFTEST PASS: 43 cases` w obu |
| `tools/package.ps1 -Version 0.0.0-test.51` i reguła paczki na zip | 0 | 425 wpisów, 0 zakazanych; z `MediaStation.pdb` jeden problem; log `5.1-dev-package-2.log`; folder usunięty |
| `git grep` z `## Verification` | 0 | brak `--generate-notes`; `gh release create` tylko w skrypcie i w opisie w `docs/release.md` |

Bramka (`tools/run-gates.ps1 -Ref ticket-5.1`, `NO_COLOR=1`, ALDER):

- Bieg 1 na `38dd2995`: `FAIL dotnet-test`, jeden test `MoonlightCatalogTests.A_silent_computer_is_no_answer…` (13,3 s przy limicie 5 s); pozostałe kroki `PASS`. Wpis `DW-NEW-5.1-3`.
- Bieg 2 na `d127380d` (ten sam kod): ten sam test czerwony (6,1 s). Zatrzymany po tym kroku, bo czerwień po raz drugi liczy się jako wada tego kodu.
- Przypadki `PublishReleaseScriptTests` biegły obok tego testu. Klasa ma teraz kolekcję z `DisableParallelization = true`, jak `CompatLayerCollection`.
- Bieg 3 na `a53563ca`: ten sam test czerwony (11,6 s), a przypadki publikacji biegły już po nim. Zatrzymany po tym kroku.
- Decision (2026-12-27 (auto), Initiative Lead): gałąź 5.1 bierze z `be39ef5c` (bilet 3.3) `ThreadPoolMinThreads` 100 w `MediaStation.Core.Tests.csproj`. Testy blokują wątki puli, więc pula musi mieć ich więcej na starcie.
- Bieg 4 na `b6eeada6`: `GATE PASS`.

Live (not-applicable: live checks off): oba live items z `## Verification` nie biegły.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 28 findings — high 0, medium 4, low 18, false 5, maybe-false 1
- findings:
  - `[low]` `[defer]` blind 1: docs/user nie jest sprawdzane pod kątem linków do kodu — bilet ogranicza tę regułę do opisu, a treść dokumentacji jest poza biletem; wpis w `deferred`.
  - `[low]` `[patch]` blind 2: kopia dokumentacji czyta indeks, nie commit — `git ls-files -s` bierze też zmianę dodaną i niezatwierdzoną; poprawka: `git ls-tree -r HEAD`, a test robi commit.
  - `[low]` `[reject]` blind 3: tag w repo z wydaniami wskazuje starą dokumentację — prawda, ale nikt nie czyta źródeł tego tagu (Updater bierze pliki wydania, dokumentację czyta się z gałęzi domyślnej); poprawka zmienia kolejność z E05-REQ-04.
  - `[medium]` `[defer]` blind 4: poprawka starszej linii cofa publiczną dokumentację — zachowanie wynika wprost z E05-REQ-06; DW-NEW-5.1-1.
  - `[medium]` `[patch]` blind 5: nic nie sprawdza, czy repo z wydaniami jest publiczne — prywatne repo przechodzi wszystkie kontrole, a aplikacja bez tokena nie widzi wydań (INV-6); poprawka: skrypt czyta `private` tego repo i staje, gdy nie jest `false`.
  - `[low]` `[reject]` blind 6: pozostały tag w repo z wydaniami nie jest wykrywany — nowe wydanie ma nowe pliki, a tylko tag wskazuje stary commit; `docs/release.md` każe usuwać z `--cleanup-tag`; kontrola to nowe wywołanie i gałąź.
  - `[low]` `[reject]` blind 7: kontrola `truncated` biegnie po szkicach — repo z wydaniami ma README i dokumentację, a obcięcie wymaga około 100 000 wpisów; wtedy żadne wydanie nie jest widoczne, a komunikat mówi, co usunąć.
  - `[low]` `[defer]` blind 8: przy prywatnym repo z kodem tag nie jest wymagany — dotyczy tylko biegu lokalnego (bilet 5.2); wpis w `deferred`.
  - `[low]` `[patch]` blind 9: rada „uruchom workflow ponownie” nie działa dla poprawek w plikach — ponowny bieg bierze ten sam commit tagu; poprawka w `docs/release.md`.
  - `[low]` `[reject]` blind 10: brak instrukcji ręcznej publikacji — bilet oddaje ten opis biletowi 5.2.
  - `[low]` `[reject]` blind 11: „dokładna kopia” nie działa po usunięciu ostatniej strony — E05-REQ-06 każe nie zmieniać dokumentacji bez plików; usunięcie wszystkich stron jest mało prawdopodobne.
  - `[false]` `[reject]` blind 12: opis wydania nie ma listy zmian — E05-REQ-05 każe brać opis z `docs/release-notes.md` i zabrania tekstu z `--generate-notes`, także bez ustawień.
  - `[low]` `[patch]` blind 13: lista zakazanych rozszerzeń ma luki — `.mjs` i `.cts` są, a `.cjs` nie ma; poprawka: dopisane `cjs`, `scss`, `tsbuildinfo`. Map wbudowanych w `.js` build nie robi, więc test nie czyta treści.
  - `[low]` `[reject]` blind 14: część zachowania nie ma testu — usunięcie symboli w `package.ps1` sprawdza krok 6 workflowu na prawdziwym zip, a pozostałe przypadki idą przez te same funkcje zatrzymania, które mają testy.
  - `[medium]` `[defer]` edge 1: stabilna poprawka starszej linii cofa dokumentację i ustawia `--latest` — ta sama przyczyna co blind 4; `--latest` dla każdej wersji stabilnej wymaga E05-REQ-01 i tak działał stary krok.
  - `[maybe-false]` `[defer]` edge 2: plik w docs/user staje się folderem albo odwrotnie — nie da się sprawdzić API GitHub bez wywołania; DW-NEW-5.1-2.
  - `[low]` `[patch]` edge 3: niezatwierdzone zmiany z indeksu mogą wyjść — ta sama przyczyna co blind 2.
  - `[medium]` `[patch]` verification 1: brak testu prywatnego repo z kodem z domyślnym adresem na nim — zmiana kontroli na listę skonfigurowanych repo przeszłaby testy, a aplikacje straciłyby aktualizacje; poprawka: nowy test.
  - `[low]` `[patch]` verification 2: nazwa gałęzi domyślnej nie jest sprawdzana — zaślepka zawsze daje `main`; poprawka: zaślepka daje `trunk`.
  - `[low]` `[patch]` verification 3: test paczki nie sprawdza odrzucenia `.cs` — poprawka: nowy przypadek self-testu i wpis w `coverage-map.json`.
  - `[low]` `[patch]` verification 4: dokumentacja z indeksu — ta sama przyczyna co blind 2.
  - `[false]` `[reject]` intent 1: testy biorą `run` kroku, a mapowanie `vars` i `secrets` tylko jako tekst — reguła `Publish` wymaga dokładnych kluczy i wartości env, więc złe mapowanie czerwieni test.
  - `[low]` `[reject]` intent 2: GitHub zastępuje zaślepka — linia Verify biletu tego wymaga, a brief zabrania prawdziwego `gh`; ryzyko jest w Design Notes.
  - `[low]` `[reject]` intent 3: dowód paczki to tekst skryptu i jednorazowa budowa — krok 6 workflowu sprawdza prawdziwy zip przy każdym tagu, więc regresja zatrzymuje publikację.
  - `[low]` `[patch]` intent 4: „zatwierdzona treść” to indeks — ta sama przyczyna co blind 2.
  - `[false]` `[reject]` intent 5: adres czytany regexem z `Settings.cs` — test porównuje go z `new UpdateSettings().Repo`, a skrypt staje, gdy nie ma dokładnie jednej linii.
  - `[false]` `[reject]` intent 6: wyjście prawdziwego `gh` poza testami — `gh` nie wypisuje tokena, a log Actions maskuje sekrety; skrypt nie daje tokena w argumentach ani w plikach.
  - `[false]` `[reject]` intent 7: punkty „Must not change” — znalezisko nie nazywa wady; nazwy plików, kontrola gałęzi, bramka i `--latest` działają jak przed zmianą.

## Design Notes

**Krok workflow.** Dokładnie dwie linie `run` i cztery zmienne env:

```yaml
      - name: Publish the release
        env:
          GH_TOKEN: ${{ github.token }}
          RELEASES_REPO: ${{ vars.RELEASES_REPO }}
          RELEASES_TOKEN: ${{ secrets.RELEASES_TOKEN }}
          VERSION: ${{ steps.version.outputs.version }}
        run: |
          ./tools/publish-release.ps1 -Version $env:VERSION -CodeRepo $env:GITHUB_REPOSITORY -AssetsDir artifacts
          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
```

**Kolejność skryptu** (PowerShell 7, `#Requires -Version 7.0`; tag to `v<Version>`; root repo to folder nad `tools/`):
1. Kontrole lokalne: wersja, ustawienia, pliki, opis, domyślny adres z `Settings.cs`.
2. Repo docelowe. Przy obu ustawieniach `gh api repos/<KOD>` daje pole `private`. Błąd odczytu kończy skrypt. Kolejność celów: `KOD`, `WYD`.
3. Odczyt: `gh api --paginate --slurp "repos/<repo>/releases?per_page=100"` dla każdego celu, a dla `WYD` także `repos/<WYD>/commits?per_page=1` (SHA commita i tree).
4. `gh release create <tag> <pliki> --repo <repo> --draft --title "MediaStation <Version>" --notes-file docs/release-notes.md`, dla wersji testowej `--prerelease`, dla `KOD` także `--verify-tag`.
5. Obiekty dokumentacji (niżej), jeszcze niewidoczne.
6. `gh release edit <tag> --repo <repo> --draft=false` z `--latest` albo `--prerelease`.
7. Zmiana gałęzi `WYD` na nowy commit dokumentacji.

**Dlaczego własna kontrola istniejących wydań.** `gh release create --draft` nie sprawdza, czy wydanie tagu już jest, i zostawia szkic po błędzie wysłania (źródło `create.go`, odczyt 2026-12-26). Szkic też liczy się jako istniejące wydanie. `--latest` jest dopiero w kroku 6, bo API nie pozwala na „latest” dla szkicu.

**Dokumentacja przez API, nie przez `git push`.** Token nie trafia do adresu ani do konfiguracji git, a zaślepka `gh` widzi każdą zmianę. Pliki daje `git -c core.quotepath=false ls-files -- docs/user`, więc przypadkowy plik z dysku nie wychodzi. Kroki: `git/trees/<sha>?recursive=1` (błąd, gdy `truncated`), blob base64 na plik, tree z `base_tree` i z `sha: null` dla starych plików pod `docs/user/`, commit, a na końcu `PATCH git/refs/heads/<default_branch>` z `force: false`. Gdy nowe tree ma ten sam SHA co obecne, commita nie ma. Treść żądań idzie przez `--input <plik tymczasowy>`; plik nie ma tokena. Ustaw `[Console]::OutputEncoding` na UTF-8, bo nazwy plików mogą mieć polskie litery.

**Zaślepka.** Plik `gh.ps1` w pierwszym folderze `PATH` zastępuje `gh` (sprawdzone 2026-12-26, ALDER). Argumenty z `?` i `=` przechodzą bez zmian, kod wyjścia działa, a zaślepka biegnie w tym samym procesie. Zapisuje argumenty, `GH_TOKEN` i treść `--input`, a odpowiada ze scenariusza testu. Ustaw `GH_HOST=stub.invalid`, jak dzisiejszy test. Folder tymczasowy ma kopię skryptu, `Settings.cs` i `docs/`. W kopii `Settings.cs` test wpisuje adres scenariusza, więc bilet 5.3 nie psuje tych testów. Tylko test zgodności adresu czyta prawdziwy plik.

**Decyzje (2026-12-26 (auto), Plan 5.1, ran on ALDER):**
- Kopia `docs/user/` to lustro: strona usunięta w repo z kodem znika też w repo z wydaniami. Powód: AD-33 mówi, że źródło jest w repo z kodem. Pliki poza `docs/user/` zostają.
- Skrypt nie usuwa szkiców sam. Bilet każe opisać sprzątanie, a usuwanie w błędnym stanie jest ryzykowne.
- Nazwa instalatora to `MediaStation-Setup.exe` (AD-32).
- „Link do kodu” w opisie to każde wystąpienie pełnej nazwy `KOD` jako osobnej nazwy. `KOD-releases` nie jest takim wystąpieniem.
- Rozszerzenia plików źródłowych: `.cs .csproj .props .targets .resx .sln .slnx .xaml .ts .tsx .mts .cts .jsx .mjs .ps1 .psm1 .psd1`, bez względu na wielkość liter.
- `package.ps1` tylko usuwa symbole. Źródeł nie usuwa po cichu, bo ich obecność to błąd, który ma pokazać test paczki.
- Skutek: ślady stosu w logu zainstalowanej aplikacji nie mają numerów linii. Wynika to wprost z E05-REQ-05.

**Ryzyka:** prawdziwe `gh` i API GitHub nie biegną w żadnym teście. Dowodem jest odbiór epiki (kroki 5–7 i 10 z AD-33). Między dwoma wywołaniami z kroku 6 jest krótka chwila, w której wydanie widać tylko w jednym repo.

## Verification

**Commands:** (PowerShell, root worktree, najpierw `$env:NO_COLOR = '1'`)
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~PublishReleaseScriptTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~CoverageMapTestScriptTests)"` -- expected: kod 0, zero czerwonych
- `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` i to samo przez `powershell -NoProfile -ExecutionPolicy Bypass -File` -- expected: `SELFTEST PASS`, kod 0 w obu edycjach
- `pwsh -NoProfile -File tools/package.ps1 -Version 0.0.0-test.51 -OutDir $env:TEMP\ms-pkg-5.1` -- expected: kod 0, ostatnia linia to ścieżka zip
- Reguła paczki na tym zip, bez live checku: wczytaj `Get-ZipForbiddenEntryProblems` z `tools/check-release-package.ps1` przez `[System.Management.Automation.Language.Parser]::ParseFile` i `Invoke-Expression`, podaj nazwy wpisów z `ZipFile.OpenRead`, potem te same nazwy z dodanym `MediaStation.pdb` -- expected: zero problemów, a potem jeden problem z `MediaStation.pdb`; na końcu usuń `$env:TEMP\ms-pkg-5.1`
- `git grep -n -e "generate-notes" -e "gh release create" -- .github docs tools/publish-release.ps1` -- expected: brak `--generate-notes` jako używanej flagi; `gh release create` tylko w skrypcie i w jego opisie
- `git diff --stat` -- expected: tylko pliki z listy zadań, bez całych plików zmienionych przez końce linii
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref ticket-5.1` w tle, limit co najmniej 60 min -- expected: `GATE PASS`

**Live (not-applicable: live checks off):**
- `tools/check-release-package.ps1 -Version 0.0.0-test.51 -Zip <zip>` pod `tools/live-run.ps1` -- expected: `VERDICT PASS`, `STEP 1` do `STEP 6` PASS
- Kopia tego zip z dodanym `MediaStation.pdb` (z nowym `.sha256`) -- expected: `STEP 3 FAIL`, nazwa `MediaStation.pdb`, kod 1

**Manual checks (if no CLI):**
- Przegląd kodu: `RELEASES_TOKEN` nie trafia do logu, pliku, argumentu ani artefaktu (decyzja z Notes biletu, wysokie ryzyko).
- Prawdziwe wydania w obu repo sprawdza użytkownik w odbiorze epiki (kroki 5–7 i 10 z AD-33).

### Merge of master 2026-12-27

Próba scalenia, ran on ALDER (płyta B760 Pro RS/D4). Commit scalenia: `fcc6b57bf7246819b61f3670cc0cfd917b089a99` (rodzice: `94a0e890` z gałęzi i `fb44277f` z `master`).

**Konflikty** (lista: `%TEMP%\mediastation-briefs\5.1-dev-2-conflicts.txt`):

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: zostały obie strony. Najpierw stoją wpisy `master` `DW-620` do `DW-623`, bez zmian. Potem stoją wpisy gałęzi `DW-NEW-5.1-1` do `DW-NEW-5.1-5`. Zmiany statusu `DW-601` i `DW-616` z `master` git scalił sam. Przed commitem: brak plików nierozwiązanych, `git diff --check` kod 0, `git grep` znaczników konfliktu bez trafień (kod 1).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` git scalił bez konfliktu. Plik ma jedno ustawienie `ThreadPoolMinThreads`.

**Przegląd:** brak. Lista konfliktów ma tylko plik z `_bmad-output/`.

**Komendy** (wszystkie na `fcc6b57b`, bez `NO_COLOR`, pod mutexem bramki dla testów i paczki):

| Komenda | Kod | Wynik |
|---------|-----|-------|
| `dotnet test` z filtrem planu | 0 | 196/196, brak czerwonych; log `%TEMP%\mediastation-briefs\5.1-dev-2-test-1.log` |
| `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` | 0 | `SELFTEST PASS: 43 cases` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` | 0 | `SELFTEST PASS: 43 cases` |
| `pwsh -NoProfile -File tools/package.ps1 -Version 0.0.0-test.51 -OutDir $env:TEMP\ms-pkg-5.1` | 0 | log `%TEMP%\mediastation-briefs\5.1-dev-2-package-1.log` |
| Reguła paczki na tym zip (funkcja z `check-release-package.ps1` przez parser) | 0 | 425 wpisów, 0 zakazanych; z `MediaStation.pdb` jeden problem; folder usunięty |
| `git grep -n -e "generate-notes" -e "gh release create" -- .github docs tools/publish-release.ps1` | 0 | brak `--generate-notes`; `gh release create` tylko w skrypcie i w opisie w `docs/release.md` |
| `git diff --stat` | 0 | pusty; `git diff --stat master...HEAD` pokazuje tylko pliki biletu |

**Bramka:** `tools/run-gates.ps1 -Ref ticket-5.1` na `fcc6b57b`, bez `NO_COLOR`.

- Kod 0, ostatnia linia `GATE PASS`.
- `DOTNET passed=7826 failed=0 skipped=0 desktopExcluded=110`
- `RUNNER dotnet passed=4664 failed=0 skipped=0`
- `RUNNER vitest passed=2760 failed=0 skipped=0`
- `RUNNER vitest-edge passed=174 failed=0 skipped=0`
- `RUNNER node passed=394 failed=0 skipped=0`
- `RUNNER selftest passed=5588 failed=0 skipped=0`
- `RUNNER check passed=2064 failed=0 skipped=20`
- Czas: 2990 s, razem z czekaniem na mutex (suma kroków około 2386 s). Log: `%TEMP%\mediastation-briefs\5.1-dev-2-gate-1.log`.

Dwa czerwone kroki z bramki przeglądu (`DW-610`, `DW-616`) w tym biegu przeszły. Live items: `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-27 (2)

Drugie scalenie (etap dev #3), ran on ALDER (płyta B760 Pro RS/D4). Commit scalenia: `7cb3146cffec9574f106ef4841b448868beaa5b4` (rodzice: `8d6c9727` z gałęzi i `0cff1566` z `master`).

**Konflikty** (lista: `%TEMP%\mediastation-briefs\5.1-dev-3-conflicts.txt`):

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: zostały obie strony. Najpierw stoją wpisy `master` `DW-624` i `DW-625`, bez zmian. Potem stoją wpisy gałęzi `DW-NEW-5.1-1` do `DW-NEW-5.1-5`, bez zmian.

**Kontrole przed commitem:** brak plików nierozwiązanych. `git diff --check` i `git diff --cached --check`: kod 0. `git grep` znaczników konfliktu w pliku z listy: brak trafień (kod 1). Wobec `master` plik ma tylko dodane linie gałęzi.

**`ThreadPoolMinThreads`:** `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` git scalił bez konfliktu. Liczba ustawień: 1.

**Przegląd i bramka po scaleniu:** brak. Konflikt był tylko w `_bmad-output/`. Pełnej bramki ten etap nie puścił, bo Epic Lead puszcza ją przy scalaniu. Liczby bramki wyżej dotyczą `fcc6b57b`, nie tego commita.

**DW-610** (Epic Lead, decyzja Initiative Leada, 2026-12-27 (auto)), po scaleniu:

- `git log master..ticket/4.4-ekran-bledu-konfiguracji-naprawia-konfiguracje -- '*RemovedProfileTests*'` nie pokazał żadnego commita. Etap zrobił więc najmniejszą równoważną zmianę.
- `tests/MediaStation.Core.Tests/RemovedProfileTests.cs`: `WaitFor` czeka przez `TestWait.Until` (limit 30 s, krok 10 ms) zamiast własnego limitu 10 s. Inne czekania z `Patience` zostały bez zmian.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~RemovedProfileTests"`, pod mutexem bramki, ran on ALDER: kod 0, build przeszedł, 18/18, brak pominiętych. Log: `%TEMP%\mediastation-briefs\5.1-dev-3-test-1.log`.
- Pełnego biegu testów ten etap nie zrobił (decyzja Initiative Leada przez Epic Leada, 2026-12-27 (auto)). Da go bramka scalenia Epic Leada.
- Wpisu `DW-610` w `deferred-work.md` etap nie zmienił.

### Liczby wcześniejszych bramek (Ticket Lead, 2026-12-27)

- Bieg etapu dev na `b6eeada6`: kod 0, `GATE PASS`, czas `not recorded` (następny bieg nadpisał folder logów).
- Biegi etapu dev 1–3 (`38dd2995`, `d127380d`, `a53563ca`): czerwone na `dotnet-test`; kod, ostatnia linia i czas `not recorded`.
- Bieg przeglądu na `22550dc0`: kod 1, `GATE FAIL`, suma kroków 2346 s (log `5.1-review-gate-1.log`).

## Auto Run Result

Status: built

Etap dev, 2026-12-27, ran on ALDER (płyta B760 Pro RS/D4). Ostatni commit kodu: `b6eeada6`.

**Zmiana.** Tag publikuje wydanie w repo z kodem i w repo z `RELEASES_REPO`. Skrypt `tools/publish-release.ps1` robi najpierw wszystkie kontrole, potem szkice we wszystkich repo, a dopiero potem pokazuje wydanie. Bez ustawień wydanie idzie tylko do repo z kodem. Paczka nie ma plików `.pdb` i `.map`.

**Pliki:**
- `tools/publish-release.ps1` (nowy): publikacja wydania w jednym albo dwóch repo i kopia `docs/user/`.
- `.github/workflows/release.yml`: ostatni krok tylko woła skrypt.
- `docs/release-notes.md` (nowy): opis każdego wydania.
- `docs/release.md`: dwa repo, ustawienia, skrypt, sprzątanie po przerwanej publikacji.
- `tools/package.ps1`: usuwa symbole przed zip.
- `tools/check-release-package.ps1`, `tools/coverage-map.json`: paczka z symbolem, mapą albo źródłem jest odrzucana; nowe przypadki self-testu.
- `tests/MediaStation.Core.Tests/PublishReleaseScriptTests.cs` (nowy): skrypt z zaślepką `gh`; klasa biegnie osobno.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`: reguła listy dozwolonych elementów kroku publikacji.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: `ThreadPoolMinThreads` 100 (jak `be39ef5c`).

**Przegląd** (thorough, cztery soczewki, 28 znalezisk; pełna lista w `## Review Triage Log`):
- Poprawione (7 wpisów): medium 2 (repo z wydaniami musi być publiczne; test prywatnego repo z domyślnym adresem na nim), low 5 (dokumentacja z `HEAD`; kiedy potrzebny jest nowy tag; trzy rozszerzenia; test gałęzi domyślnej; test `.cs`).
- Odłożone (4 wpisy w `deferred`): linki w `docs/user` (low); poprawka starszej linii cofa dokumentację (medium, `DW-NEW-5.1-1`); tag przy prywatnym repo z kodem (low, bilet 5.2); strona zamieniona na folder (medium, niesprawdzone, `DW-NEW-5.1-2`).
- Odrzucone (13 wierszy):
  - blind 3: tag w repo z wydaniami wskazuje starą dokumentację. Nikt nie czyta źródeł tego tagu.
  - blind 6: pozostały tag w repo z wydaniami. Pliki wydania są nowe.
  - blind 7: kontrola `truncated` po szkicach. Wymaga około 100 000 wpisów.
  - blind 10: brak instrukcji ręcznej publikacji. To bilet 5.2.
  - blind 11: usunięcie ostatniej strony. E05-REQ-06 każe wtedy nic nie zmieniać.
  - blind 12: opis bez listy zmian. Wymaga tego E05-REQ-05.
  - blind 14: część zachowania bez testu. Te drogi używają funkcji, które mają testy, a paczkę sprawdza krok 6 workflowu.
  - intent 1: mapowanie `vars` i `secrets`. Pilnuje go reguła `Publish`.
  - intent 2: zaślepka zamiast GitHub. Tego wymaga bilet.
  - intent 3: dowód paczki. Krok 6 workflowu sprawdza prawdziwy zip.
  - intent 5: adres z regexu. Test porównuje go z kodem aplikacji.
  - intent 6: wyjście prawdziwego `gh`. `gh` nie wypisuje tokena, a log maskuje sekrety.
  - intent 7: punkty „Must not change”. Znalezisko nie nazywa wady.

**Dalszy przegląd: tak** (dwa wpisy medium poprawione). Niesprawdzone ryzyko: żaden test nie biegnie z prawdziwym `gh` ani z API GitHub. Dotyczy to szkiców, `release edit --latest`, `--verify-tag`, listy wydań ze szkicami, API drzew i commitów oraz pola `private`.

**Weryfikacja** (ALDER, `NO_COLOR=1`):
- `tools/run-gates.ps1 -Ref ticket-5.1` na `b6eeada6`: kod 0, `GATE PASS`, `DOTNET passed=7747 failed=0`, `selftest passed=5588 failed=0`, `check passed=2062 failed=0`, `MAP gap=0`.
- Trzy wcześniejsze biegi były czerwone na jednym teście czasu z kodu Moonlight (`DW-NEW-5.1-3`). Zapis w `## Implementation Notes`.
- Komendy z `## Verification` po poprawkach: kod 0 (tabela w `## Implementation Notes`).
- Przegląd kodu: `RELEASES_TOKEN` nie trafia do logu, pliku, argumentu ani artefaktu.
- Live items: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają:**
- Prawdziwe wydania w obu repo sprawdza dopiero odbiór epiki (kroki 5–7 i 10 z AD-33).
- Między dwoma `release edit` wydanie widać przez chwilę tylko w jednym repo.
- Także bez ustawień opis bierze się z `docs/release-notes.md`, a nie z `--generate-notes`.
- Ślady stosu zainstalowanej aplikacji nie mają numerów linii.
- Test `A_silent_computer_is_no_answer…` nadal mierzy czas na prawdziwym zegarze.

## Independent review

Przegląd `bmad-review` (osobna sesja), 2026-12-27, ran on ALDER (płyta B760 Pro RS/D4). Diff `master...518b1dce` bez `_bmad-output`. Soczewki: adversarial (15), edge-case-hunter (12), verification-gap (3). Soczewki redakcyjne nie dotyczą diffu z kodem. Każda soczewka biegła osobno; tylko edge-case-hunter dostał ten plan jako `claims`.

Wynik: 30 znalezisk: 13 patch, 7 defer, 10 reject. Ważność: medium 6, low 23, false 1.

**Założenia o `gh` i API GitHub** (źródła `cli/cli` z gałęzi `trunk` i dokumentacja REST, odczyt 2026-12-27; bez prawdziwego wywołania):

| Założenie | Wynik |
|-----------|-------|
| `gh release edit` znajduje szkic po tagu | Tak. `FetchRelease` szuka też szkicu po oczekującym tagu (GraphQL). |
| `--latest` w `release edit` | Tak. Wysyła `make_latest=true` razem z `draft=false`. |
| `--verify-tag` | Tak. Sprawdza `refs/tags/<tag>` w zdalnym repo, zanim powstanie szkic. |
| `release create --draft` nie sprawdza istniejącego wydania i zostawia szkic po błędzie wysłania | Tak. Własna kontrola skryptu jest potrzebna. |
| Lista wydań zawiera szkice | Tak, ale tylko dla tokena z prawem zapisu. Token bez zapisu nie widzi szkicu, a potem i tak nie utworzy własnego. |
| `sha: null` w `git/trees` usuwa plik; `truncated` | Tak. Para plik i folder o tej samej ścieżce nie jest opisana (`DW-NEW-5.1-2`). |
| Uprawnienie „Workflows” przy tworzeniu i edycji wydania | Nie dotyczy. GitHub porównuje cel z gałęzią domyślną, a skrypt nie podaje celu, więc cel to ta gałąź. |

**`RELEASES_TOKEN`:** nie trafia do logu, pliku, argumentu ani artefaktu. Skrypt daje go tylko przez `GH_TOKEN` wywołaniom dla repo z wydaniami i usuwa go z env procesu. Artefakt z logami bramki powstaje przed krokiem publikacji i ma tylko folder bramki. Testy sprawdzają teraz także pliki po biegu. Zostaje ryzyko wspólnego joba (`DW-NEW-5.1-4`).

**Patch** (commit `784270e0`):

- `[medium]` verification 1: żaden test nie miał strony, która jest w obu repo. Usunięcie warunku `$kept` skasowałoby aktualne strony, a testy byłyby zielone. Dodane do danych testu.
- `[low]` verification 2: dane testu nie miały podfolderu (`tree`) pod `docs/user/`. Dodany.
- `[low]` verification 3, edge 9: `gh release edit` może zwrócić błąd po udanej zmianie. Komunikat i `docs/release.md` każą teraz sprawdzić stan repo.
- `[low]` edge 12: kontrola `truncated` biegła po szkicach, wbrew regule „każda kontrola przed pierwszą zmianą”. Odczyt drzewa jest teraz przed szkicami.
- `[low]` adversarial 6, edge 5: `RELEASES_REPO` mogło być starą nazwą repo z kodem (GitHub przekierowuje). Skrypt porównuje teraz `id` obu repo.
- `[low]` adversarial 9, edge 4: skrypt wysyłał każdą stronę przy każdym wydaniu. Teraz wysyła tylko zmienione, a bez zmian nie wysyła nic. Reszta w `DW-NEW-5.1-5`.
- `[low]` adversarial 10, edge 10: przerwany bieg nie zostawia komunikatu. Skrypt wypisuje commit dokumentacji od razu, komunikat o istniejącym szkicu odsyła do sprzątania, a `docs/release.md` opisuje ten przypadek.
- `[low]` edge 11: przy niezmiennych wydaniach nie można użyć tagu ponownie. Dopisane w `docs/release.md`.
- `[low]` adversarial 14: testy nie sprawdzały plików. Teraz szukają obu tokenów w kopii repo i w folderze tymczasowym oraz pilnują, że nie zostaje plik `.tmp`.

**Defer:**

- `[medium]` adversarial 3, edge 1, edge 2: poprawka starszej linii cofa dokumentację i „Latest”. `DW-NEW-5.1-1`.
- `[medium, unverified]` edge 3: strona zamieniona na folder. `DW-NEW-5.1-2`.
- `[medium]` adversarial 5: sekret w jobie, w którym biegł kod z npm i NuGet. `DW-NEW-5.1-4` (nowy).
- `[low]` adversarial 8: linki do kodu w `docs/user/`. Jest już w `deferred`.
- `[low]` edge 8: tag przy prywatnym repo z kodem. Jest już w `deferred` (bilet 5.2).

**Reject:**

- `[false]` adversarial 1: brak uprawnienia do workflowów. Powód w tabeli założeń.
- `[low]` adversarial 2: tag w repo z wydaniami wskazuje commit przed nową dokumentacją. Updater bierze pliki wydania, a dokumentację czyta się z gałęzi domyślnej. Kolejność i flagi ustala kontrakt.
- `[low]` adversarial 4: najpierw szkic w repo z wydaniami. Kontrakt ustala kolejność `KOD`, `WYD`; sprzątanie szkicu jest opisane.
- `[low]` adversarial 7, edge 7: tag bez wydania w repo z wydaniami. Pliki wydania są wtedy nowe, a stary jest tylko commit, na który wskazuje tag. `docs/release.md` każe go usunąć.
- `[low]` adversarial 11: stary `MediaStation-Setup.exe` w folderze. E05-REQ-05 każe go wysłać, gdy jest; w workflow folder powstaje od zera. Kontrola wersji należy do epic-instalator.
- `[low]` adversarial 12: tag przesunięty w czasie biegu. Wymaga ręcznego przesunięcia tagu w czasie bramki i było możliwe także przed zmianą.
- `[low]` adversarial 13: dwa tagi naraz. Zmiana gałęzi bez `force` nie traci danych, a `docs/release.md` opisuje ten błąd.
- `[low]` adversarial 15: `ThreadPoolMinThreads` 100. To decyzja Initiative Leada z 2026-12-27.
- `[low]` edge 6: prywatne repo z kodem bez ustawień. Kontrakt (E05-REQ-02) zabrania wtedy pytania o widoczność.

**Weryfikacja** (ALDER, kod `784270e0`):

| Komenda | Kod | Wynik |
|---------|-----|-------|
| `dotnet test` z filtrem planu | 0 | 196/196; log `%TEMP%\mediastation-briefs\5.1-review-test-1.log` |
| Mutacje skryptu (`$kept`, typ `tree`, `id`, pominięcie bez zmian) | 2 | każda czerwieni co najmniej jeden test; skrypt przywrócony |
| `check-release-package.ps1 -SelfTest` w `pwsh` i `powershell` | 0 | `SELFTEST PASS: 43 cases` w obu |
| `package.ps1 -Version 0.0.0-test.51` i reguła paczki | 0 | 425 wpisów, 0 problemów; z `MediaStation.pdb` jeden problem; folder usunięty |
| `git grep` z `## Verification` | 0 | brak `--generate-notes` |
| `run-gates.ps1 -SelfTest` w `powershell` i `pwsh` (przed poprawkami; `run-gates.ps1` bez zmian) | 0 | `SELFTEST PASS (55 cases)` w obu |
| `run-gates.ps1 -Ref 5.1-review` bez `NO_COLOR` | 1 | `GATE FAIL`: dwa czerwone kroki, oba spoza kodu biletu (niżej); log `%TEMP%\mediastation-briefs\5.1-review-gate-1.log` |

Live items: `not-applicable`, powód `live checks off`.

**Czerwona bramka** (bieg 1 na `22550dc0`; pozostałe kroki `PASS`):

- `FAIL dotnet-test`: `RemovedProfileTests.A_profile_in_use_is_deleted_when_the_browser_lets_go`, `the store did not get there in time` (15 s). To `DW-610`: test ma własny limit 10 s. Sam na tym samym kodzie przechodzi (kod 0, 1,7 s; log `5.1-review-test-2.log`).
- `FAIL check-checks-module [7]`: `fetch-interceptor-refuses-the-new-tab-without-the-switch`. To `DW-616`: log pokazuje kody ANSI w środku szukanego tekstu. Naprawa `ec4f6764` (backlog-63) jest na `master`, ale nie na tej gałęzi. Bramki etapu dev biegły z `NO_COLOR=1`, więc tego nie pokazały.
- Drugiego biegu nie było. Bez naprawy z `master` drugi krok byłby znów czerwony. Wciągnięcie `master` ma konflikt w `deferred-work.md` i należy do Ticket Leada.
