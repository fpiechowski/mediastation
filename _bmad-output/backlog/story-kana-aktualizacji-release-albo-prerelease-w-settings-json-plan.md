---
title: 'Kanał aktualizacji release albo prerelease w settings.json'
type: feature
ticket: '31'
created: '2026-12-03'
status: built
baseline_revision: '7ba30d70ab6be2f07024d72d56a906c7e465f4e0'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/backlog/story-kana-aktualizacji-release-albo-prerelease-w-settings-json.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** MediaStation nie da się przełączyć na kanał prerelease. Updater pyta tylko `releases/latest` (GitHub nie zwraca tam prerelease), a `UpdateOffer.Decide` odrzuca każdy prerelease. Instancja testów odbioru na UM760 nie dostaje więc wersji bez pełnego release.

**Approach:** Klucz `update.channel` (`release` | `prerelease`, domyślnie `release`) w `settings.json`, jak w AD-17, punkt „Kanał aktualizacji”. Na kanale `release` Updater działa jak dziś. Na kanale `prerelease` Updater czyta jedną stronę listy wydań (`releases?per_page=30`) i oferuje najwyższą wersję wyższą od własnej spośród wydań, które przechodzą dzisiejsze sprawdzenia bez odrzucenia `prerelease`.

## Boundaries & Constraints

**Always:**
- AD-17 („Kanał aktualizacji”, zaktualizowane w `7ba30d7`) wiąże: enum Core `UpdateChannel` (`Release`, `Prerelease`; JSON `release`, `prerelease`) w `UpdateSettings.Channel`, domyślnie `Release`; `Decide` dostaje kanał jako ostatni parametr z wartością domyślną `UpdateChannel.Release`; reguła listy to czysta funkcja `UpdateOffer.Choose` w Core; `UpdateEndpoint.ReleasesUrl` to szew testów, a parametry pozycyjne rekordu się nie zmieniają; limit odpowiedzi listy to 4 MiB; wpis `updateCheck` dostaje pole `channel`.
- Wersja niższa lub równa własnej nie jest oferowana na żadnym kanale (`notNewer`), także gdy własna wersja to prerelease.
- `draft` nie jest oferowany na żadnym kanale. Nieczytelna lista odrzuconych (`rejectedUnreadable`) blokuje ofertę na obu kanałach.
- Pobranie pyta to samo źródło co sprawdzenie na danym kanale i decyduje tą samą funkcją.
- Testy bez sieci: atrapa transportu i override pętli zwrotnej. Żaden test nie łączy się z GitHubem.
- Testy czerwone najpierw: nowe testy kryteriów 1, 3 i 4 padają na starej logice asercją, nie błędem kompilacji (punkt „Krok czerwony” w Design Notes).

**Never:**
- Nie zmieniać: domyślnego kanału `release`, weryfikacji `.sha256`, listy odrzuconych i rollbacku, `UpdateGate`, `IsAllowedAsset`, `.github/workflows/release.yml`, `tools/check-update.ps1`, Orchestratora, AD, UX ani specyfikacji.
- Bez przełącznika kanału w UI (initiative-shell-moonlight-settings), bez cofania wersji, bez tokenu GitHub, bez stronicowania listy.
- Nie ruszać `src/MediaStation.Core/Input`, `src/MediaStation.App/Platform/Input` (backlog-29), `.nimbalyst/trackers/*` ani innych plików backlogu.
- Bez live checków, bez uruchamiania aplikacji i Edge (live checks off).

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwany wynik | Błąd |
|---|---|---|---|
| Kanał jawny | `"update": { "channel": "release" }` albo `"prerelease"` | walidacja przechodzi, `Channel` to `Release` albo `Prerelease` | brak |
| Brak klucza | `"update": {}` albo brak `update` | `Channel` = `Release` | brak |
| Zła wartość | `"beta"`, `""`, `"Release"`, `"PRERELEASE"`, `null`, `1` | config odrzucony | jeden `ConfigError("settings.json", "$.update.channel", "zła wartość albo typ")` |
| `release`, prerelease w `releases/latest` | `Decide(..., Release)` na `v0.0.1-rc.1` z `prerelease: true` | brak oferty | `prerelease`, jak dziś |
| `prerelease`, nowszy prerelease | `Decide(..., Prerelease)`, bieżąca `0.0.0`, `v0.0.1-rc.1` z `prerelease: true` | oferta `0.0.1-rc.1` | brak |
| `prerelease`, release wyższy od prerelease | `Choose("1.1.0", [v1.2.0-rc1 (pre), v1.2.0])`, każda kolejność listy | oferta `1.2.0` | brak |
| Draft na liście | `Choose("0.0.0", [v0.0.2 draft, v0.0.1-rc.1 pre])` | oferta `0.0.1-rc.1` | brak |
| Sam draft | `Choose("0.0.0", [v0.0.2 draft])` | brak oferty | `draft` |
| Bez cofania | bieżąca `1.3.0-rc1`, kanał `release`, `v1.2.0` | brak oferty | `notNewer` |
| Powrót na release | bieżąca `1.3.0-rc1`, kanał `release`, `v1.3.0` | oferta `1.3.0` | brak |
| Nic nie przechodzi | `Choose` bez oferty | powód wydania o najwyższej wersji spośród wydań z poprawnym tagiem; bez takiego `badTag` | `updateCheckNoUpdate {reason}` |
| Pusta lista | `Choose("0.0.0", [])` | brak oferty | `badTag`; Updater nie woła `Choose` dla pustej tablicy (`updateCheckNoRelease`) |
| Lista odrzuconych nieczytelna | `rejected` = `null`, nowsze wydanie | brak oferty | `rejectedUnreadable` |
| Lista: zła odpowiedź | tekst nie jest tablicą JSON albo element nie przechodzi `GitHubRelease.Parse` | brak oferty | `updateCheckFailed {reason: invalidRelease}` |
| Lista: pusta albo 404 | `[]` albo HTTP 404 | brak oferty | `updateCheckNoRelease`; przy pobraniu `releaseChanged` |
| Lista większa niż 4 MiB | transport rzuca `UpdateTransportException` | brak oferty | `updateCheckFailed` z powodem transportu, jak dziś |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Config/Settings.cs` -- `UpdateSettings` (linia 44). Dodać `UpdateChannel Channel { get; init; } = UpdateChannel.Release;` i enum `UpdateChannel { Release, Prerelease }` w tym pliku (namespace `MediaStation.Core.Config`). Zła wartość daje `StrictEnumConverter` (`src/MediaStation.Core/Contracts/StrictEnumConverter.cs`, dokładna nazwa camelCase) i `ConfigValidation.StructureError` (`src/MediaStation.Core/Config/ConfigValidation.cs:181`, powód `WrongValueReason` = „zła wartość albo typ”). Kod walidacji się nie zmienia.
- `src/MediaStation.Core/Update/UpdateOffer.cs` -- `Decide` (linia 28) dostaje ostatni parametr `UpdateChannel channel = UpdateChannel.Release`; sprawdzenie `release.Prerelease` (linia 38) działa tylko dla `Release`. Nowa `public static RequestParse<UpdateOffer> Choose(string current, IReadOnlyList<GitHubRelease> releases, IReadOnlyList<RejectedVersion>? rejected, UpdateEndpoint endpoint)`: woła `Decide(..., UpdateChannel.Prerelease)` dla każdego wydania; oferta to wynik o najwyższej wersji według `VersionOrder.Compare` (remis: pierwsze w kolejności listy). Bez oferty: powód `Decide` dla wydania o najwyższej wersji spośród wydań z tagiem `v` i poprawną nazwą (`VersionFolder.IsValidName`; remis: pierwsze w kolejności listy), a bez takiego wydania `BadTag`.
- `src/MediaStation.Core/Update/GitHubRelease.cs` -- dodać `public static RequestParse<IReadOnlyList<GitHubRelease>> ParseList(string text)`: tablica JSON, a każdy element przechodzi `Parse` (np. `element.GetRawText()`); inaczej `InvalidRelease`. Pusta tablica to pusta lista (Updater zamienia ją na `noRelease`).
- `src/MediaStation.Core/Update/UpdateEndpoint.cs` -- własność `public string ReleasesUrl { get; init; } = string.Empty;` poza parametrami pozycyjnymi. `Resolve` ustawia ją w obu gałęziach (linie 35 i 53) z tego samego originu co `LatestUrl`: `https://api.github.com/repos/{repo}/releases?per_page=30` albo `{origin}/repos/{repo}/releases?per_page=30`.
- `src/MediaStation.App/Update/Updater.cs` -- nowy opcjonalny parametr konstruktora na końcu: `UpdateChannel channel = UpdateChannel.Release`. Stała `ReleaseListLimit = 4 * 1024 * 1024` obok `ReleaseJsonLimit` (linia 27). `CheckCoreAsync` (linia 250): `updateCheck` z polami w kolejności `api` (adres faktycznie pytany), `current`, `channel` (`"release"` | `"prerelease"`). `FetchReleaseAsync` (linia 300): na `Prerelease` GET `ReleasesUrl` z `ReleaseListLimit` i `ParseList`; pusta lista to `noRelease`; reszta (404, status, timeout, `cancelled`, `UpdateTransportException`) jak dziś. Decyzja w obu miejscach (linie 275 i 400) przez jedną prywatną metodę: `Release` → `Decide(...)`, `Prerelease` → `Choose(...)`. Lista odrzuconych czytana raz na decyzję. Komentarz klasy (linie 17–22) uzupełnić o kanał.
- `src/MediaStation.App/CompositionRoot.cs:504` -- `new Updater(...)` dostaje `channel: config.Settings.Update.Channel`. `UpdaterSetup` bez zmian. `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` szuka tekstu `new Updater(`, więc nazwa wywołania zostaje.
- `tools/samples/config/settings.json` -- dodać `"channel": "release"` w `update` (jawny domyślny klucz). Plik czytają też `tools/check-update.ps1:920` i `tools/MediaStation.Checks.psm1:988`; kanał `release` nie zmienia ich zachowania.
- `tools/samples/config/invalid/settings-update-channel-unknown.json` -- nowy: `{ "update": { "channel": "beta" } }`.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- `Sample_config_files_are_valid` (linia 195), `InvalidSamples` (linia 271), wzór testu enumów `Enum_in_other_case_comma_list_or_number_is_wrong_value` (linia 389), test schematu `Settings_schema_has_no_required_fields_and_is_closed` (linia 1559), pomocnicze `Validate`/`Loaded`/`SingleError`/`Files`.
- `tests/MediaStation.Core.Tests/UpdateLogicTests.cs` -- pomocnicze `Release(tag, draft, prerelease, origin, sha)`, `ReasonOf`, `Github`, `Local`; istniejący `A_draft_and_a_prerelease_are_not_offered` (linia 236) zostaje bez zmiany asercji.
- `tests/MediaStation.App.Tests/UpdaterTests.cs` -- `Create` (linia 58), `ReleaseJson`, `Serve`, `FakeTransport` (linia 922; `GetTextAsync` dziś ignoruje `uri`, a `Limits` nazywa każde zapytanie `"latest"`). Istniejące testy i ich asercje zostają.
- `docs/release.md` -- linie 15–16 (prerelease nie trafia do Updatera), 89–96 („Where it looks”), 102 („Download”), 107 („Limits”). Język: angielski.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- format wpisu jak DW-416 (linia 4528): nagłówek `### DW-…`, `origin`, `location`, `source_spec`, `severity`, `reason`, `owner`, `status`.
- Bez zmian, tylko do odczytu: `src/MediaStation.Core/Supervise/VersionOrder.cs` (SemVer 2.0: `1.2.0` > `1.2.0-rc1`), `src/MediaStation.App/Update/UpdaterSetup.cs`, `src/MediaStation.App/Update/HttpUpdateTransport.cs`, `.github/workflows/release.yml`, `tools/check-update.ps1` (czyta pola `updateCheck` po nazwie, więc nowe pole `channel` go nie psuje).

## Tasks & Acceptance

**Execution:**
- [x] Krok czerwony -- `src/MediaStation.Core/Config/Settings.cs` (tylko enum `UpdateChannel`, bez własności `Channel`), `src/MediaStation.Core/Update/UpdateOffer.cs` (parametr `channel` w `Decide`, ignorowany; `Choose` jako stub: pusta lista daje `BadTag`, inaczej `Decide(current, releases[0], rejected, endpoint)`), potem nowe testy z punktów niżej. Zbudować i uruchomić nowe testy Core; zapisać w planie nazwy czerwonych testów i komunikaty asercji -- dowód z kryterium 8.
- [x] `src/MediaStation.Core/Config/Settings.cs` -- własność `UpdateSettings.Channel`, domyślnie `Release` -- kryterium 1.
- [x] `src/MediaStation.Core/Update/UpdateOffer.cs` -- prawdziwa reguła kanału w `Decide` i pełna `Choose` (Code Map); komentarz XML z regułą i odwołaniem do AD-17 i backlog-31 -- kryteria 2–6.
- [x] `src/MediaStation.Core/Update/GitHubRelease.cs` -- `ParseList` -- źródło kanału `prerelease`.
- [x] `src/MediaStation.Core/Update/UpdateEndpoint.cs` -- `ReleasesUrl` w `Resolve` -- szew testów (kryterium 7).
- [x] `src/MediaStation.App/Update/Updater.cs` -- kanał w konstruktorze, źródło, limit, decyzja i wpis `updateCheck` (Code Map) -- kryteria 2, 3, 7.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- przekazać kanał z configu do `Updater` -- kanał działa po restarcie MediaStation.
- [x] `tools/samples/config/settings.json`, `tools/samples/config/invalid/settings-update-channel-unknown.json` -- przykładowe configi -- `verify`.
- [x] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- (czerwone) `Update_channel_release_and_prerelease_are_valid` (Theory: `release`, `prerelease`; `Assert.Empty(errors)` i `Assert.NotNull(config)`, bez czytania `Channel`); (czerwone) `Update_channel_other_value_case_or_type_is_wrong_value` (Theory: `"beta"`, `""`, `"Release"`, `"PRERELEASE"`, `null`, `1`; jeden błąd `$.update.channel`, „zła wartość albo typ”); wiersz `settings-update-channel-unknown.json` w `InvalidSamples` (czerwony przez istniejący Theory); po kroku czerwonym: `Missing_update_channel_is_release` (`{}` i `"update": {}`), w `Update_channel_release_and_prerelease_are_valid` asercja wartości `Channel`, w `Sample_config_files_are_valid` asercja `Channel == Release`, w teście schematu klucze `update.properties` = `["repo", "channel"]` -- kryterium 1.
- [x] `tests/MediaStation.Core.Tests/UpdateLogicTests.cs` -- (czerwone) `On_the_prerelease_channel_a_newer_prerelease_is_offered` (`Decide`, kryterium 3); (czerwone) `A_higher_release_wins_over_a_lower_prerelease` (`Choose`, obie kolejności listy, kryterium 4); (czerwone) `A_draft_is_skipped_and_never_offered_on_the_prerelease_channel` (`Choose` z draftem pierwszym oferuje prerelease; sam draft daje `draft`; `Decide` draftu na `Prerelease` daje `draft`); strażnik `On_the_release_channel_and_by_default_a_prerelease_is_still_rejected` (zielony na bazie, kryterium 2); `Choosing_never_goes_back_below_the_current_version` (`1.3.0-rc1`: `v1.2.0` → `notNewer` na obu kanałach, `v1.3.0` → oferta; kryterium 5); `When_nothing_is_offered_the_reason_is_that_of_the_highest_version` (np. `[v0.0.3 bez .sha256, v0.0.2 pre]` → `noAssets`; same złe tagi → `badTag`; pusta lista → `badTag`; `rejected` = `null` → `rejectedUnreadable`; lista odrzuconych z najwyższą wersją → oferta następnej niższej; adres zasobu spoza prefiksu → `assetUrlRejected`; kryterium 6); `The_releases_url_is_the_list_of_thirty_on_the_same_origin` (`Github` i `Local`); `A_release_list_json_gives_the_releases_and_anything_else_is_invalid` (`ParseList`: tablica dwóch, `[]`, `{}`, `[5]`, `[{"tag_name":5}]`, „not json”) -- kryteria 3–6.
- [x] `tests/MediaStation.App.Tests/UpdaterTests.cs` -- `FakeTransport`: zapis każdego `uri` (`Requested`), odpowiedź listy (`ListJson`, `ListStatus`) dla ścieżki kończącej się na `/releases`, nazwa w `Limits` `"releases"` dla listy (dla `latest` bez zmian); `Create` z opcjonalnym `channel`. Testy: `On_the_prerelease_channel_the_check_asks_the_release_list_and_offers_a_newer_prerelease` (adres `{Origin}/repos/{Repo}/releases?per_page=30`, limit 4 MiB, `updateCheck` `api` i `channel` `prerelease`, `UpdateAvailable`, brak zapytania `releases/latest`); `On_the_release_channel_the_check_logs_the_channel_and_asks_latest_only`; `On_the_prerelease_channel_a_download_takes_the_offer_from_the_list` (`UpdateStaged`, drugie zapytanie listy); `An_empty_list_or_404_is_no_release_and_a_bad_list_is_invalid_release` (`updateCheckNoRelease` ×2, `updateCheckFailed {reason: invalidRelease}`) -- kryterium 7.
- [x] `docs/release.md` -- kanał `update.channel`, adres listy, reguła oferty, brak cofania wersji, limit 4 MiB, pole `channel` wpisu `updateCheck`; zdanie z linii 15–16 tylko dla kanału `release` -- dokumentacja zgodna z kodem.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-backlog-31-1` na końcu pliku: `tools/check-update.ps1` ma stand-in tylko dla `releases/latest`, więc żaden live check nie biegnie na kanale `prerelease` (lista `releases?per_page=30`); severity low; owner Backlog Lead; status open -- dług zapisany.

**Acceptance Criteria:**
- Given `settings.json` z `"update": { "channel": "prerelease" }` i lista wydań z nowszym prerelease, when Updater sprawdza aktualizację, then pyta `releases?per_page=30` originu endpointu, loguje `updateCheck` z `channel: "prerelease"` i wysyła `UpdateAvailable` z wersją tego prerelease.
- Given `settings.json` bez `update.channel` albo z `"release"`, when Updater sprawdza aktualizację, then pyta tylko `releases/latest`, loguje `channel: "release"`, a wszystkie testy `UpdateLogicTests`, `UpdaterTests` i `UpdaterSetupTests` sprzed zmiany przechodzą bez zmiany asercji.
- Given kanał `prerelease` i oferta wybrana przy sprawdzeniu, when przychodzi `DownloadUpdate` tej wersji, then Updater pyta listę ponownie, decyduje przez `Choose` i kończy `UpdateStaged`; inna najwyższa wersja daje `releaseChanged` z `cause: otherVersion`, jak dziś.
- Given `settings.json` z `update.channel` innym niż `release` i `prerelease`, when MediaStation waliduje config, then config jest odrzucony z jednym błędem `$.update.channel` „zła wartość albo typ”, a `tools/samples/config/settings.json` przechodzi walidację.
- Given baza `7ba30d7` z samymi stubami kroku czerwonego, when biegną nowe testy kryteriów 1, 3 i 4, then każdy pada asercją (nie kompilacją), a plan zapisuje ich nazwy i komunikaty.

## Implementation Notes

**Dev backlog-31, 2026-12-03, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).** Baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0` (`git merge-base --is-ancestor` exit 0).

**Krok czerwony (kryterium 5).** Na stubach (enum `UpdateChannel` w `Settings.cs` bez własności `Channel`; `Decide` z ignorowanym parametrem `channel`; `Choose` jako stub `Decide(current, releases[0], ...)`) bieg `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~UpdateLogicTests|FullyQualifiedName~ConfigValidationTests)"` dał exit 2, 368 testów, 14 czerwonych, 0 błędów kompilacji (log `%TEMP%\mediastation-briefs\backlog-31-dev-red.log`). Czerwone testy i komunikaty asercji:
- `UpdateLogicTests.On_the_prerelease_channel_a_newer_prerelease_is_offered` (kryterium 3): `Assert.IsType() Failure: Value is not the exact type` (`Decide` zwraca `Invalid("prerelease")`, nie `Parsed`).
- `UpdateLogicTests.A_higher_release_wins_over_a_lower_prerelease` (kryterium 4): ten sam komunikat `Assert.IsType() Failure` (stub bierze pierwsze wydanie listy, prerelease).
- `UpdateLogicTests.A_draft_is_skipped_and_never_offered_on_the_prerelease_channel`: `Assert.IsType() Failure: Value is not the exact type`.
- `UpdateLogicTests.Choosing_never_goes_back_below_the_current_version`: `Assert.IsType() Failure` (test dodatkowy, nie wymagany krokiem czerwonym).
- `UpdateLogicTests.When_nothing_is_offered_the_reason_is_that_of_the_highest_version`: `Assert.Equal() Failure: Strings differ, Expected: "noAssets", Actual: "prerelease"` (stub; patrz Decyzje o poprawce przykładu).
- `ConfigValidationTests.Update_channel_release_and_prerelease_are_valid(channel: "release")` i `(channel: "prerelease")` (kryterium 1): `Assert.Empty() Failure: Collection was not empty`, błąd `nieznane pole „channel”`.
- `ConfigValidationTests.Update_channel_other_value_case_or_type_is_wrong_value` ×6 (`"beta"`, `""`, `"Release"`, `"PRERELEASE"`, `null`, `1`): `Assert.Equal() Failure: Values differ`; oczekiwano powodu `zła wartość albo typ`, jest `nieznane pole „channel”`.
- `ConfigValidationTests.Invalid_sample_is_rejected_with_one_named_error(sample: "settings-update-channel-unknown.json", ...)`: ten sam komunikat `Values differ`.

Strażnik `On_the_release_channel_and_by_default_a_prerelease_is_still_rejected` był zielony na stubach, jak planowano.

**Po kroku czerwonym.** Wykonane wg Code Map: `UpdateSettings.Channel` (domyślnie `Release`); `Decide` z kanałem (`prerelease` odrzucany tylko na `Release`, `draft` zawsze); `Choose` (najwyższa oferta, remis: pierwsze wydanie listy; bez oferty powód wydania o najwyższej wersji z poprawnym tagiem, inaczej `badTag`); `GitHubRelease.ParseList`; `UpdateEndpoint.ReleasesUrl` (własność `init`, ustawiana w obu gałęziach `Resolve`); `Updater`: parametr `channel`, `ReleaseListLimit` 4 MiB, jedna metoda decyzji dla sprawdzenia i pobrania, `Fetch` niesie listę wydań (jedno wydanie dla `releases/latest`), pusta lista to `noRelease`, pole `channel` w `updateCheck` po `current`; `CompositionRoot` przekazuje `config.Settings.Update.Channel`; `docs/release.md` uzupełniony; `tools/samples/config/settings.json` ma `"channel": "release"`; wpis `DW-NEW-backlog-31-1` na końcu `deferred-work.md`.

**Decyzje (auto, 2026-12-03, Dev backlog-31, ALDER):**
- Przykład planu dla `When_nothing_is_offered_the_reason_is_that_of_the_highest_version`, `[v0.0.3 bez .sha256, v0.0.2 pre]` → `noAssets`, przeczył regule planu i macierzy: `v0.0.2` jest poprawną ofertą, więc `Choose` ją oferuje, a `noAssets` wydania `v0.0.3` jej nie ukrywa. Kod trzyma regułę. Test dostał dwa wydania bez `.sha256` dla `noAssets` i osobną asercję oferty `0.0.2` dla pary z planu. Macierz i intent-contract bez zmian.
- `CompositionRootStartupOrderTests.The_updater_is_built_only_from_the_approved_endpoint_...` przypina dokładną listę argumentów `new Updater(...)` (kończy się na `log)`); plan tego nie przewidział. Nowy argument `channel: config.Settings.Update.Channel` wszedł do wzorca regex tego testu. To jedyna zmiana asercji w istniejących testach i przypina okablowanie, nie logikę kryterium 2.
- `CompositionRoot.cs` zostaje w CRLF: `CompositionRootStartupOrderTests` i `OskWindowSourceTests` czytają jego tekst z końcami CRLF (przypadkowa konwersja na LF dała 2 czerwone w biegu 1; naprawiona bez zmiany testów).
- Test `On_the_prerelease_channel_a_download_of_a_version_that_is_no_longer_the_highest_is_release_changed` dodany ponad plan: pokrywa `cause: otherVersion` z kryterium 3.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 29 findings — high 0, medium 2, low 16, false 11, maybe-false 0
- findings:
  - Blind Hunter
    - `[low]` `[patch]` Mojibake in the `UpdaterTests.cs` section header comment — patched: line rewritten as UTF-8 (no other damaged line; grep).
    - `[low]` `[reject]` `ReleasesUrl` defaults to `string.Empty`, so a hand-built endpoint on `prerelease` gives `new Uri("")` — product endpoints always come from `Resolve`; a `UriFormatException` is caught by the generic catch of the check and download runs (`updateCheckFailed unexpected`); AD-17 fixes the shape; a guard adds behaviour for a state the product cannot reach.
    - `[false]` `[reject]` One bad element fails the whole list — the matrix row "Lista: zła odpowiedź" demands `invalidRelease` for an element that fails `Parse`.
    - `[medium]` `[patch]` Missing `Updater` tests on `prerelease` (download with empty list or 404, drafts only, 4 MiB transport error, rejected list) — patched: 6 tests added to `UpdaterTests.cs` (rejected, unreadable rejected, drafts only, transport error `tooLarge`, download with `[]` at 200 and 404).
    - `[false]` `[reject]` Plan file is stale — the plan is finished in Finalize (`## Auto Run Result`, status); the example in Tasks is outside `<intent-contract>` and the Dev decision records why the code differs.
    - `[false]` `[reject]` Placeholder `DW-NEW-backlog-31-1` instead of a real number — the brief orders this placeholder; the Backlog Lead numbers it.
    - `[low]` `[patch]` Polish XML comments in `Settings.cs` against the language rule — patched: both new comments are English.
    - `[low]` `[patch]` Class comment of `Updater` still says a download asks `releases/latest` — patched: now says the source of the channel.
    - `[low]` `[reject]` Channel name hand-rolled in `updateCheck` — two values, pinned by `updateCheck` assertions in `UpdaterTests`; the fix (a shared mapping) is more than a direct correction.
    - `[false]` `[reject]` Settings reference not updated — grep of the repo: only `docs/release.md` lists `update.*` keys, and it is updated.
    - `[false]` `[reject]` `Decide` takes `channel` publicly — AD-17 binds `Decide` with the channel as its last parameter.
    - `[low]` `[reject]` Regex test of the `new Updater(...)` call is brittle — existing convention of that file; the fix is a refactor out of this ticket.
  - Edge Case Hunter
    - `[false]` `[reject]` Bad element blocks the list — same as above (matrix row).
    - `[low]` `[reject]` Empty `ReleasesUrl` — same as above.
    - `[low]` `[reject]` Tie between equal versions depends on list order — the plan fixes ties to the first release of the list (deterministic); `VersionFolder.IsValidName` rejects build metadata, so equal versions need a duplicated tag.
    - `[low]` `[patch]` Mojibake header — same root cause as the Blind Hunter row; patched.
    - `[low]` `[reject]` A higher version outside the first 30 is never offered, with no log signal — AD-17 and the ticket exclude paging; a log field adds surface.
    - `[false]` `[reject]` Claim "existing assertions unchanged" is false for `CompositionRootStartupOrderTests` — disclosed in Implementation Notes (Decyzje); it pins wiring, not the logic of criterion 2.
    - `[low]` `[reject]` `updateCheck` has a new `channel` field on the `release` channel — `check-update.ps1` reads fields by name (SelfTest exit 0); the field is required by AD-17.
  - Verification Gap Reviewer
    - `[medium]` `[patch]` Rejected list not tested through `Updater` on `prerelease` — patched with the same tests as the missing-tests row above.
    - `[low]` `[reject]` `CompositionRoot` passes the channel (only a source-text pin) — the root cannot run in a test (class comment of the pin); the fix is a new factory, out of scope.
    - `[low]` `[patch]` Stale `Updater` class comment (Other findings) — same as the Blind Hunter row; patched.
  - Intent Alignment Auditor (descriptive; each divergence is one row)
    - `[false]` `[reject]` Reading B1 (pick the highest, then check it) against B2 (highest offerable) — the matrix row "Nic nie przechodzi" and AD-17 choose B2; documented in the Dev decision.
    - `[low]` `[reject]` Config to `Updater` join is not tested end to end — same as the `CompositionRoot` row.
    - `[low]` `[reject]` Requirement 5 is tested at `Decide` and `Choose`, not through `Updater` — `Updater` calls the same two functions with its own current version; no new logic sits in the join.
    - `[low]` `[reject]` Requirement 7 uses the in-process fake transport, not a loopback server — the ticket's `verify` asks for no network; the stand-in is recorded as `DW-NEW-backlog-31-1`.
    - `[false]` `[reject]` Requirement 2 and the changed pin regex — disclosed (see above).
    - `[false]` `[reject]` Red evidence is not in the diff — it is recorded in Implementation Notes with the log path; the diff holds only the final state by design of the red step.
    - `[false]` `[reject]` Items outside the ticket text (docs, DW entry, `ReleasesUrl` default, mojibake) — the plan lists docs and DW; the other two are covered above.

## Design Notes

**Krok czerwony.** Stuby nie zmieniają zachowania bazy. Własność `UpdateSettings.Channel` przychodzi dopiero po kroku czerwonym, bo już sama własność daje walidacji klucz `channel` i jej testy przeszłyby na starej logice. Testy configu w kroku czerwonym czytają więc tylko `Errors` i `Config`. Na bazie `"channel": "prerelease"` daje błąd `nieznane pole „channel”`, a `"beta"` ma ścieżkę `$.update.channel` z tym samym powodem, więc oba testy padają na `Assert.Empty` albo `Assert.Equal` powodu. `Decide` ze stubem ignoruje kanał i zwraca `prerelease`, więc `Assert.IsType<Parsed>` pada. `Choose` ze stubem decyduje tylko o pierwszym elemencie, więc lista z prerelease albo draftem na początku pada. Strażnik kanału `release` jest zielony na bazie z założenia (kryterium 2 chroni dzisiejsze zachowanie).

**Kształt `Choose`** (szkic, nie wiąże nazw lokalnych):

```csharp
Parsed? best = null; Invalid? reason = null; string? reasonVersion = null;
foreach (var release in releases)
{
    var decision = Decide(current, release, rejected, endpoint, UpdateChannel.Prerelease);
    // Parsed: keep it when its version is higher than best's (ties: the first one).
    // Invalid with a valid tag: keep its reason when its version is higher than reasonVersion's.
}
return best ?? reason ?? No(BadTag);
```

**Decyzje (auto, 2026-12-03, Plan backlog-31, ALDER):**
- Enum `UpdateChannel` leży w `Settings.cs` (namespace `MediaStation.Core.Config`) obok `UpdateSettings`, jak inne enumy configu; `Core.Update` już używa `Core.Config` (`UpdateEndpoint` woła `ConfigValidation`).
- `Choose` nie dostaje kanału: to reguła kanału `prerelease`. Kanał `release` zostaje przy `Decide` na `releases/latest`.
- Remis wersji na liście (to samo `VersionOrder`) wygrywa pierwsze wydanie w kolejności API, więc wynik jest deterministyczny.
- Pole `channel` w `updateCheck` stoi po `current`, więc kolejność pól sprzed zmiany zostaje.
- `ReleasesUrl` to własność `init` z wartością domyślną `string.Empty`, bo AD-17 zabrania zmiany parametrów pozycyjnych; każdy endpoint produktu pochodzi z `Resolve`, który ją ustawia.
- Wpis `DW-NEW-backlog-31-1` zamiast rozbudowy `check-update.ps1`: live checki są wyłączone, a skrypt jest poza granicami biletu.

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home), sprawdzona w planie 2026-12-03. Etap planu nie uruchamiał testów. Pełny wynik każdego pełnego biegu testów idzie do pliku logu, który podaje brief etapu dev; plan zapisuje ścieżkę, polecenie, kod wyjścia i commit.

**Commands:**
- `dotnet build -c Release` -- expected: 0 błędów.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~UpdateLogicTests|FullyQualifiedName~ConfigValidationTests)"` na stubach kroku czerwonego -- expected: tylko nowe testy kryteriów 1, 3 i 4 czerwone, każdy z komunikatem asercji; nazwy i komunikaty zapisane w Implementation Notes. (Gdy runner nie przyjmuje `--project`, użyć ścieżki projektu jako argumentu.)
- `dotnet test --filter "Category!=Desktop"` raz, po implementacji -- expected: wszystko zielone; pełny wynik w pliku logu.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` -- expected: exit 0 (self-test na fixturze, nie live check; potwierdza, że skrypt dalej czyta wpisy `updateCheck`).

**Wykonane w etapie dev (Dev backlog-31, 2026-12-03, ran on ALDER, `B760 Pro RS/D4`, Windows 11 Home; baza `7ba30d7`; commit w `## Auto Run Result`):**
- `dotnet build -c Release` -- exit 0, 0 błędów, 18 ostrzeżeń (stare, xUnit1051 i CA1416). Log: `%TEMP%\mediastation-briefs\backlog-31-dev-build-1.log`.
- Krok czerwony (`dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&(FullyQualifiedName~UpdateLogicTests|FullyQualifiedName~ConfigValidationTests)"`, na stubach) -- exit 2, 14 czerwonych z 368, wszystkie asercją; log `%TEMP%\mediastation-briefs\backlog-31-dev-red.log`; nazwy i komunikaty w Implementation Notes.
- `dotnet test --filter "Category!=Desktop"` -- bieg 1: exit 2, 3 czerwone z 5936 (2 przez przypadkową konwersję `CompositionRoot.cs` na LF, 1 błędny przykład planu; patrz Decyzje); log `%TEMP%\mediastation-briefs\backlog-31-dev-test-1.log`. Bieg 2 (po naprawie): exit 2, 1 czerwony (`CompositionRootStartupOrderTests`, wzorzec argumentów `new Updater(`); log `backlog-31-dev-test-2.log`. Bieg 3 (po naprawie wzorca): **exit 0, 5936 testów, 0 nieudanych, 0 pominiętych**; log `%TEMP%\mediastation-briefs\backlog-31-dev-test-3.log`. Bieg 4 (po poprawkach przeglądu; wcześniej `dotnet build -c Release` exit 0, 0 błędów, log `backlog-31-dev-build-2.log`): **exit 0, 5942 testów, 0 nieudanych, 0 pominiętych**; log `%TEMP%\mediastation-briefs\backlog-31-dev-test-4.log`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` -- exit 0, `SELFTEST PASS: 84 cases`; log `%TEMP%\mediastation-briefs\backlog-31-dev-selftest.log`.
- Audyt macierzy I/O: każdy wiersz ma test, który biegł w biegu 3. Kanał jawny i brak klucza: `Update_channel_release_and_prerelease_are_valid`, `Missing_update_channel_is_release`. Zła wartość: `Update_channel_other_value_case_or_type_is_wrong_value`, wiersz `InvalidSamples`. `release` z prerelease: `On_the_release_channel_and_by_default_a_prerelease_is_still_rejected`. `prerelease` z nowszym prerelease: `On_the_prerelease_channel_a_newer_prerelease_is_offered`. Release wyższy od prerelease: `A_higher_release_wins_over_a_lower_prerelease`. Draft: `A_draft_is_skipped_and_never_offered_on_the_prerelease_channel`. Bez cofania i powrót na release: `Choosing_never_goes_back_below_the_current_version`. Nic nie przechodzi, pusta lista, lista odrzuconych nieczytelna: `When_nothing_is_offered_the_reason_is_that_of_the_highest_version`. Zła odpowiedź listy, pusta lista i 404: `A_release_list_json_gives_the_releases_and_anything_else_is_invalid`, `On_the_prerelease_channel_an_empty_list_or_404_is_no_release_and_a_bad_list_is_invalid_release`. Lista większa niż 4 MiB: limit 4 MiB sprawdza `On_the_prerelease_channel_the_check_asks_the_release_list_and_offers_a_newer_prerelease` (`Limits`), a wyjątek transportu idzie starą ścieżką `UpdateTransportException`.

**Live (not-applicable: live checks off):**
- Aktualizacja instancji na UM760 z prawdziwego prerelease na kanale `prerelease` -- `not-applicable`, powód `live checks off`; część odbioru na UM760.
- `tools/check-update.ps1` (biegi A–R, G) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (dev i przegląd `thorough` zakończone; weryfikacja zewnętrzna wyłączona, `fp-verification` nie biegnie).
Etap: Dev backlog-31, 2026-12-03, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0`, gałąź `ticket/backlog-31-kanal-aktualizacji-release-albo-prerelease-w`. Commit z pracą: patrz `git log` gałęzi (SHA w handoffie).

**Zmiana.** `update.channel` (`release` | `prerelease`, domyślnie `release`) w `settings.json`. Na `prerelease` Updater czyta `releases?per_page=30` i oferuje najwyższą wersję wyższą od własnej (bez `draft`, bez cofania wersji); sprawdzenie i pobranie decydują tą samą funkcją.

**Pliki.**
- `src/MediaStation.Core/Config/Settings.cs` -- enum `UpdateChannel`, `UpdateSettings.Channel`.
- `src/MediaStation.Core/Update/UpdateOffer.cs` -- `Decide` z kanałem, nowa `Choose`.
- `src/MediaStation.Core/Update/GitHubRelease.cs` -- `ParseList`.
- `src/MediaStation.Core/Update/UpdateEndpoint.cs` -- `ReleasesUrl`.
- `src/MediaStation.App/Update/Updater.cs` -- kanał, źródło, limit 4 MiB, wspólna decyzja, pole `channel` w `updateCheck`.
- `src/MediaStation.App/CompositionRoot.cs` -- przekazanie kanału z configu.
- `tools/samples/config/settings.json`, `tools/samples/config/invalid/settings-update-channel-unknown.json` -- przykładowe configi.
- `tests/MediaStation.Core.Tests/{ConfigValidationTests,UpdateLogicTests,CompositionRootStartupOrderTests}.cs`, `tests/MediaStation.App.Tests/UpdaterTests.cs` -- testy (czerwone najpierw, patrz Implementation Notes).
- `docs/release.md` -- kanał, adres listy, reguła oferty, limit.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-backlog-31-1`.

**Przegląd (`thorough`, 4 soczewki, 29 znalezisk).** Naprawione (patch): 2 `medium` (brak testów `Updater` na kanale `prerelease`, w tym lista odrzuconych: 6 testów dodanych) i 5 `low` (nagłówek z mojibake w `UpdaterTests.cs`, komentarze po angielsku w `Settings.cs`, komentarz klasy `Updater`; dwa wiersze to duplikaty). Odroczone (defer): 0. Odrzucone: 22 (11 `false`, 11 `low`), każde z powodem w `## Review Triage Log`. `followup_review_recommended`: `false` (0 `high`, 1 wpis `medium` załatany, mniej niż 2).

**Weryfikacja.** Końcowy bieg na załatanym drzewie: `dotnet build -c Release` exit 0, 0 błędów (log `%TEMP%\mediastation-briefs\backlog-31-dev-build-2.log`); `dotnet test --filter "Category!=Desktop"` exit 0, 5942 testów, 0 nieudanych, 0 pominiętych (log `%TEMP%\mediastation-briefs\backlog-31-dev-test-4.log`). Wcześniejsze biegi 1 do 3 opisane w `## Verification`; self-test `tools/check-update.ps1 -SelfTest` exit 0 (84 przypadki). Pozycje live: `not-applicable`, powód `live checks off`.

**Ryzyka.** Brak testu od configu do `Updater` poza wzorcem tekstu w `CompositionRootStartupOrderTests` (korzeń kompozycji nie biega w teście). `check-update.ps1` nie ma stand-inu dla listy wydań: `DW-NEW-backlog-31-1`. Jeden istniejący test (`CompositionRootStartupOrderTests`) dostał nowy argument we wzorcu (decyzja w Implementation Notes).
