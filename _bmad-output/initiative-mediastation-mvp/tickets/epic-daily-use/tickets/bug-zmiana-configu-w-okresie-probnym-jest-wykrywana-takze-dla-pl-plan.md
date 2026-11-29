---
title: 'Zmiana configu w okresie próbnym jest wykrywana także dla pliku skopiowanego ze starszą datą zapisu'
type: 'bugfix'
ticket: '15'
created: '2026-11-29'
status: done
baseline_revision: '743d22f5d384254da49c077c077db94df6db4114'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Nadpisanie istniejącego pliku configu plikiem ze starszą datą zapisu nie zmienia żadnego czasu, który czyta stempel.
    evidence: |-
      NTFS przy nadpisaniu w miejscu zachowuje czas utworzenia, bierze czas zapisu ze źródła i nie rusza czasu folderu (sonda w Design Notes). Wykryłby to tylko skrót treści we wpisie `configErrors` (RejectedVersions, SupervisorRun; wpis 14.14). Zapisane jako DW-399.
    location: >-
      src/MediaStation.App/Supervise/VersionFolderStore.cs (ConfigFolderStamp)
    severity: low
  - summary: >-
      Komentarze `IConfigStamp` (SupervisorRun.cs) i `ConfigChanged` (RejectedVersions.cs) mówią jeszcze "newest write time of a file".
    evidence: |-
      Stempel liczy teraz też czas utworzenia plików i czas zapisu folderu. Pliki należą do wpisu 14.14 albo są poza zakresem 14.15. Zapisane w DW-399.
    location: >-
      src/MediaStation.Core/Supervise/SupervisorRun.cs:152-167, src/MediaStation.Core/Supervise/RejectedVersions.cs:38
    severity: low
---

<intent-contract>

## Intent

**Problem:** `ConfigFolderStamp.LatestWrite()` (`src/MediaStation.App/Supervise/VersionFolderStore.cs:144-165`) czyta tylko `LastWriteTimeUtc` plików w `config\`. Nowy plik skopiowany z innego komputera albo przeniesiony do `config\` ma starszy `LastWriteTime` niż wpis `configErrors`, więc `RejectedVersions.ClearOnReady` nie usuwa wpisu po prawdziwej naprawie, a skutek DW-376 wraca (retro B3, RM2).

**Approach:** Stempel to najpóźniejszy z czasów: `LastWriteTimeUtc` folderu `config\` oraz `LastWriteTimeUtc` i `CreationTimeUtc` każdego pliku bezpośrednio w folderze. Kontrakt `IConfigStamp` i reguła `ClearOnReady` zostają bez zmiany.

## Boundaries & Constraints

**Always:** Zmiana tylko w klasie `ConfigFolderStamp` (z jej komentarzem XML) i w `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs`. Wynik w UTC z offsetem zero. `null`, gdy folderu nie ma albo nie ma w nim pliku (czas samego folderu bez pliku się nie liczy). Podfoldery i ich pliki się nie liczą. Błąd odczytu dalej rzuca wyjątek (loguje go `SupervisorRun`). CRLF w obu plikach.

**Never:** Bez zmiany `SupervisorRun.cs` (także komentarza `IConfigStamp`), `SuperviseMode.cs`, `RejectedVersions.cs`, formatu `rejected-versions.json` i AD-17: te pliki ma wpis 14.14 albo są poza zakresem. Bez skrótu treści plików i bez nowego pliku stanu. Bez zmiany asercji w `RejectedVersionsTests` i `SupervisorRunConfigErrorsTests`.

## I/O & Edge-Case Matrix

Wpis `configErrors` z `RejectedAt` = T. „Stary” = przed T, „nowy” = po T.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Kopia jako nowy plik (AC1) | plik: zapis stary, utworzenie nowe; folder stary | stempel = czas utworzenia; wpis usunięty z `configChanged` | brak |
| Usunięcie i kopia albo przeniesienie do folderu | czasy pliku stare; zapis folderu nowy | stempel = czas zapisu folderu; wpis usunięty | brak |
| Edycja w Notatniku | plik: zapis nowy, utworzenie stare; folder stary | stempel = czas zapisu pliku; wpis usunięty | brak |
| Config bez zmiany (AC2) | wszystkie czasy stare | stempel ten sam przy dwóch odczytach; wpis zostaje | brak |
| Plik w podfolderze | `sub\deep.json` z czasami nowymi | ignorowany | brak |
| Brak folderu albo pusty folder | — | `null` | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/Supervise/VersionFolderStore.cs:140-165` -- `ConfigFolderStamp(string configDir) : IConfigStamp`, metoda `LatestWrite()`: jedyne miejsce zmiany. Użyj `File.GetCreationTimeUtc`, `File.GetLastWriteTimeUtc`, `Directory.GetLastWriteTimeUtc`; zwrot jak teraz: `new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc))`.
- `src/MediaStation.Core/Supervise/RejectedVersions.cs:127-151` -- `ClearOnReady(list, currentVersion, configWrittenAt)`: usuwa wpis `ConfigErrors`, gdy `RejectedAt < configWrittenAt`, z powodem `ConfigChanged`. Tylko do odczytu; testy wołają ją z prawdziwym stemplem.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:683-704` -- `ClearRejected` woła `Ports.Config.LatestWrite()` i `ClearOnReady`. Tylko do odczytu (wpis 14.14).
- `src/MediaStation.App/Supervise/SuperviseMode.cs:43` -- `new ConfigFolderStamp(configDir)`; `tests/MediaStation.Core.Tests/SuperviseModeSourceTests.cs:83` sprawdza ten tekst. Bez zmiany.
- `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs:43-79` -- trzy testy `ConfigFolderStamp`; klasa ma `_tmp` i `Dispose`. App.Tests referuje Core (`RejectedVersions`, `RejectedVersion` dostępne).
- Aplikacja tylko czyta `config\` (`CompositionRoot.cs:186`, `ConfigFileReader`), więc czas zapisu folderu zmienia się tylko przy zmianie z zewnątrz.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs` -- najpierw testy, przed zmianą kodu. Każdy test ustawia czasy jawnie (`File.SetLastWriteTimeUtc`, `File.SetCreationTimeUtc`), a czas folderu (`Directory.SetLastWriteTimeUtc`) na końcu, po utworzeniu wszystkich plików. Wpis: `RejectedVersion("1.2.4", T = 2026-11-20 UTC, RejectedVersions.ConfigErrors, 1)`, bieżąca wersja `"1.2.3"`. (1) AC1: plik zapis 2026-11-01, utworzenie 2026-11-25, folder 2026-11-01; asercje: stempel = 2026-11-25 i `ClearOnReady` daje jeden `Removed` z `ConfigChanged`; (2) folder: oba czasy pliku 2026-11-01, folder 2026-11-25; stempel = 2026-11-25, wpis usunięty; (3) AC2: wszystkie czasy 2026-11-01, dwa odczyty dają tę samą wartość, wpis w `Kept`, `Removed` puste; (4) Notatnik: zapis pliku 2026-11-25, utworzenie i folder 2026-11-01; wpis usunięty; (5) w istniejącym teście `..._newest_write_...` ustaw `CreationTimeUtc` plików `apps.json` i `settings.json` oraz czas folderu na `older` (plik w `sub` dostaje oba czasy `newest`); oczekiwana wartość zostaje `newer` -- testy 1 i 2 są dowodem czerwieni na asercji, testy 3–5 są zielone przed i po poprawce.
- [x] `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- w `LatestWrite()` licz maksimum z czasu zapisu folderu i obu czasów każdego pliku; folder liczy się tylko, gdy jest co najmniej jeden plik; popraw komentarz XML klasy (AD-17, 14.4, 14.15, DW-376) -- naprawa B3.

**Acceptance Criteria:**
- Given wpis `configErrors` i plik configu zastąpiony kopią o starym `LastWriteTime` i nowym `CreationTime`, when supervisor liczy stempel configu i stosuje `ClearOnReady`, then wpis znika z powodem `configChanged`; ten test pada na kodzie bazowym na asercji, nie na kompilacji.
- Given config bez zmiany od zapisu wpisu, when supervisor liczy stempel, then stempel jest ten sam i wpis zostaje.
- Given poprawka, when biegną `RejectedVersionsTests` i `SupervisorRunConfigErrorsTests`, then przechodzą bez zmiany asercji (`git diff` bazy nie dotyka tych plików).

## Implementation Notes

- Dev 14.15, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), gałąź `ticket/14.15-zmiana-configu-w-okresie-probnym-jest-wykrywana`, baza `743d22f5d384254da49c077c077db94df6db4114`. `git merge-base --is-ancestor` baza -> HEAD: exit 0.
- Testy najpierw: pięć nowych testów w `VersionFolderStoreTests.cs` (helper `PutConfigFile`, stałe `StampOld`, `StampRejectedAt`, `StampNew`, `ClearConfigErrors`) i przebudowany test `..._newest_write_...` (czasy utworzenia i folderu jawnie na `older`). Na kodzie bazowym czerwone były dokładnie dwa testy, na asercji `Assert.Equal` (kompilacja OK): `A_file_copied_with_an_old_write_time_and_a_new_creation_time_changes_the_stamp_and_clears_the_config_errors_entry` i `A_file_moved_into_the_folder_with_old_times_changes_the_stamp_through_the_write_time_of_the_folder`; pozostałe 27 testów klasy zielone.
- `ConfigFolderStamp.LatestWrite()` liczy maksimum z czasu zapisu i utworzenia każdego pliku bezpośrednio w folderze, a czas zapisu folderu dodaje tylko, gdy jest co najmniej jeden plik. Pomocnik `Latest`. Zwrot bez zmiany: UTC, offset zero. Oba pliki zachowują CRLF w każdej linii.
- Decision (2026-11-29 (auto), Dev 14.15): przypadek z Open planu (nadpisanie w miejscu plikiem ze starszą datą) zostaje poza zakresem (decyzja z briefu Ticket Leada); zapisany jako DW-399 razem z nieaktualnymi komentarzami `IConfigStamp` i `ConfigChanged` (pliki wpisu 14.14).
- Po przeglądzie: poprawiony komentarz XML klasy (pliki w podfolderach nie liczą się, ale dodanie albo usunięcie podfolderu rusza czas folderu; ograniczenie nadpisania w miejscu, DW-399).

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 14 findings — high 0, medium 0, low 11, false 3, maybe-false 0
- findings:
  - `[low]` `[defer]` Blind Hunter 1: nadpisanie istniejącego pliku plikiem ze starszą datą nie zmienia stempla — prawda (sonda NTFS w Design Notes), ale brief uznaje to za poza zakresem 14.15; wpis DW-399.
  - `[low]` `[patch]` Blind Hunter 2, Edge Case 1 i 3: czas folderu rusza przy dodaniu, usunięciu i zmianie nazwy wpisu, a komentarz mówił "subfolders are not looked at" — komentarz XML poprawiony. Skutek (usunięcie pliku albo podfolderu liczy się jako zmiana configu) to wybór planu: najwyżej jedna próba startu więcej.
  - `[low]` `[reject]` Blind Hunter 3: testy ustawiają czasy ręcznie zamiast kopiować plik — czasy muszą być jawne, żeby test był powtarzalny; zachowanie prawdziwego kopiowania pokazuje sonda NTFS; projekt jest tylko na Windows (net10.0-windows).
  - `[false]` `[reject]` Blind Hunter 4a: brak testu pustego folderu z nowym czasem zapisu — `ConfigFolderStamp_of_an_empty_folder_is_null` tworzy folder w chwili testu (czas zapisu "teraz") i oczekuje `null`.
  - `[false]` `[reject]` Blind Hunter 4b: brak testu nieistniejącego folderu — `ConfigFolderStamp_of_a_missing_folder_is_null` istnieje.
  - `[low]` `[reject]` Blind Hunter 4c i Edge Case 2: plik usunięty między `EnumerateFiles` a odczytem czasu daje 1601 bez wyjątku — nieszkodliwe (maksimum ignoruje 1601), a zabezpieczenie dodałoby gałąź bez dowodu, że da się ją trafić.
  - `[low]` `[reject]` Blind Hunter 5: pola statyczne i helpery w środku klasy testowej — kosmetyka.
  - `[low]` `[defer]` Blind Hunter 6 i Verification Gap (Other 1): nieaktualne komentarze `IConfigStamp` (`SupervisorRun.cs`), `ConfigChanged` (`RejectedVersions.cs`) i brak zmiany AD-17 — pliki wpisu 14.14 i architektura są poza zakresem; zapisane w DW-399.
  - `[low]` `[reject]` Edge Case 4: `ShellWindow.OnLoaded` tworzy brakujący `config\icons`, co rusza czas folderu — prawda, ale tylko przy pierwszym uruchomieniu powłoki bez tego folderu, a skutek to jedna próba startu więcej; poprawka wymagałaby wyjątków w stemplu. Opisane w DW-399.
  - `[low]` `[reject]` Verification Gap (Other 2): brak testu, że usunięcie pliku rusza stempel — ten sam skutek co wiersz 2 (czas folderu); pokrywa go test przeniesienia.
  - `[low]` `[reject]` Intent Alignment 1: testy działają na poziomie `ConfigFolderStamp` + `ClearOnReady`, nie przez `SupervisorRun` — `SupervisorRun` nie zmienia się, a `SupervisorRunConfigErrorsTests` przeszły bez zmiany asercji; kontrakt `IConfigStamp` bez zmiany.
  - `[false]` `[reject]` Intent Alignment 2: czas folderu wykracza poza intencję — plan zapisał to jako decyzję z sondą NTFS (usunięcie i kopia w mniej niż 15 s zachowuje stary czas utworzenia, ale rusza czas folderu); intencja zostawia wybór planowi.
  - `[low]` `[reject]` Intent Alignment 3: brak testu pliku nadpisanego w miejscu (stary czas utworzenia) — ten sam przypadek co pierwszy wiersz (DW-399).
  - `[low]` `[reject]` Intent Alignment 4: zmiana przygotowania istniejącego testu `..._newest_write_...` — wymuszona poprawką (świeży czas utworzenia podniósłby wynik), asercje bez zmiany.

## Design Notes

Decision (2026-11-29 (auto), Plan 14.15): maksimum z `LastWriteTimeUtc` folderu oraz `LastWriteTimeUtc` i `CreationTimeUtc` plików, nie skrót treści. Powód: skrót wymaga zapisu skrótu we wpisie `configErrors` (`RejectedVersions`, `SupervisorRun`) albo nowego pliku stanu, a brief ogranicza zmianę do `ConfigFolderStamp`; `SupervisorRun` ma wpis 14.14.

Sonda NTFS na UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29, `File.Copy`, `Copy-Item -Force`, `Shell.Application.CopyHere` w `%TEMP%`:
- kopia jako nowy plik: `CreationTime` = teraz, `LastWriteTime` ze źródła;
- usunięcie i kopia w mniej niż 15 s: `CreationTime` stary (tunneling NTFS), ale `LastWriteTime` folderu = teraz; dlatego czas folderu jest w stemplu;
- przeniesienie z tego samego woluminu: oba czasy pliku stare, `LastWriteTime` folderu = teraz;
- nadpisanie istniejącego pliku (także „Zamień” w Explorerze): `CreationTime` pliku bez zmiany, `LastWriteTime` i NTFS `ChangeTime` ze źródła, czas folderu bez zmiany.

Ograniczenie: nadpisania pliku w miejscu plikiem ze starszą datą żaden czas nie wykrywa. To wymaga skrótu treści we wpisie (druga opcja retro, RM2), czyli zmiany `RejectedVersions` i `SupervisorRun`: poza tym wpisem, do decyzji Ticket Leada (wpis DW).

## Verification

Etap verification: off. Kontrole na żywo: off (decyzja użytkownika 2026-11-29). Każde polecenie zapisz w `Records` z poleceniem, kodem wyjścia i commitem; wyjście `dotnet test` do pliku `*.log` poza repo.

**Commands:**
- `git merge-base --is-ancestor 743d22f5d384254da49c077c077db94df6db4114 HEAD` -- expected: exit 0.
- Przed zmianą `VersionFolderStore.cs`, z nowymi testami: `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~VersionFolderStoreTests&Category!=Desktop" -p:SkipWebBuild=true *> <tmp>\14.15-red.log` -- expected: exit różny od 0, kompilacja OK, czerwone są testy 1 i 2 na asercji (nazwy w planie).
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true` -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true *> <tmp>\14.15-test.log` -- expected: exit 0, raz. Czerwony test: nazwa w planie i porównanie z `master` (znany flake DW-348).
- `git diff --stat 743d22f5d384254da49c077c077db94df6db4114` -- expected: tylko `VersionFolderStore.cs`, `VersionFolderStoreTests.cs` i ten plan; kilka linii, nie całe pliki (CRLF).

**Live (not-applicable: live checks off):**
- Kopia configu z innego komputera albo pendrive'a na UM760 po wpisie `configErrors`, potem gotowość i `configChanged` w logu supervisora: `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Verification Records

Wszystkie polecenia: UM760 (MEDIASTATION, F7BSI, EliteMini Series), worktree `soft-mountain`. Wyjście `dotnet` w `%TEMP%\ms1415\*.log` (poza repo). "Commit" to baza `743d22f5d384254da49c077c077db94df6db4114` z niezacommitowanymi zmianami tego ticketu (commit powstaje po weryfikacji).
- `git merge-base --is-ancestor 743d22f5d384254da49c077c077db94df6db4114 HEAD` — exit 0, commit 743d22f5.
- `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~VersionFolderStoreTests&Category!=Desktop" -p:SkipWebBuild=true` (nowe testy, stary kod) — exit 2, commit 743d22f5 + tylko testy; kompilacja OK, 2 czerwone na `Assert.Equal` (nazwy w Implementation Notes), 27 zielonych (`14.15-red.log`).
- `dotnet build MediaStation.slnx -p:SkipWebBuild=true` — exit 0, 0 błędów; 14 ostrzeżeń, żadne z `VersionFolderStore*` (wcześniejsze CS8602 w `OrchestratorLoopTests.cs` i xUnit2031), commit 743d22f5 + zmiany (`14.15-build.log`); po poprawce komentarza ponownie exit 0 (`14.15-build2.log`).
- `dotnet test --solution MediaStation.slnx --filter "Category!=Desktop" -p:SkipWebBuild=true` — exit 0, 5644 zielonych, 0 czerwonych, commit 743d22f5 + zmiany (`14.15-test.log`); po poprawce komentarza ponownie exit 0, 5644 zielonych (`14.15-test2.log`). Bez czerwonego testu, więc DW-348 nie wystąpił.
- `git diff --stat 743d22f5d384254da49c077c077db94df6db4114` — `VersionFolderStore.cs`, `VersionFolderStoreTests.cs` (+96/-6), plan i wpis DW-399 w `deferred-work.md` (+9); `RejectedVersionsTests` i `SupervisorRunConfigErrorsTests` nietknięte (AC3).
- Audyt macierzy I/O: kopia jako nowy plik -> test 1; usunięcie i kopia albo przeniesienie -> test 2; edycja w Notatniku -> test 4; config bez zmiany -> test 3; plik w podfolderze -> przebudowany test `..._ignores_a_file_in_a_subfolder` i test folderu bez pliku; brak folderu i pusty folder -> dwa istniejące testy. Każdy wiersz ma test, który przeszedł.
- Żywy punkt (kopia configu z innego komputera na UM760): `not-applicable`, powód `live checks off`; idzie do odbioru epiki.

## Auto Run Result

- Dev 14.15, 2026-11-29, UM760 (MEDIASTATION, F7BSI, EliteMini Series). Status: `built`. Route `full`, review `thorough` (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).
- Zmiana: `ConfigFolderStamp.LatestWrite()` liczy maksimum z czasu zapisu i utworzenia plików oraz czasu zapisu folderu (gdy jest plik). Pliki: `src/MediaStation.App/Supervise/VersionFolderStore.cs` (poprawka i komentarz XML), `tests/MediaStation.App.Tests/VersionFolderStoreTests.cs` (5 nowych testów, 1 przebudowany), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-399), ten plan.
- Przegląd: 14 findingów (low 11, false 3); 1 patch (komentarz XML), 2 odroczone (DW-399), 11 odrzuconych z powodami w `## Review Triage Log`. Patch: komentarz, więc bez zmiany zachowania.
- Zalecenie przeglądu następczego: `followup_review_recommended: false` (zero patchy high i medium).
- Weryfikacja: patrz `## Verification Records`; wszystkie polecenia zielone.
- Ryzyka resztkowe: nadpisanie pliku configu w miejscu plikiem ze starszą datą dalej nie czyści wpisu `configErrors` (DW-399); żywy punkt na UM760 `not-applicable` (live checks off), do odbioru epiki.

- Plan 14.15, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), worktree `soft-mountain`, gałąź `ticket/14.15-zmiana-configu-w-okresie-probnym-jest-wykrywana`, HEAD `743d22f5d384254da49c077c077db94df6db4114`.
- Status: `ready-for-dev` (halt after planning). Route `full` (pinned), risk `low`.
- Render `render_skill.py` dał `[WinError 5]` przy publikacji; powtórka przez `tools/render-skill-retry.py` przeszła (AGENTS.md).
- Bez zmian kodu; sondy NTFS tylko w `%TEMP%` (Design Notes).
