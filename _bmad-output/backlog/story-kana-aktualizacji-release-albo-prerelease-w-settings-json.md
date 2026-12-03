---
id: 31
type: story
title: "Kanał aktualizacji release albo prerelease w settings.json"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-44"
remote: "nimbalyst://MED-44"
tracker_status: backlog
---

# Kanał aktualizacji release albo prerelease w settings.json

## Description

Użytkownik zgłosił (2026-12-03): nie da się przełączyć MediaStation na kanał prerelease. Kanał jest potrzebny do testów acceptance: instancja na UM760 ma się aktualizować bez pełnego release. Decyzja użytkownika (2026-12-03): kanał dystrybucji (`release` albo `prerelease`) to klucz configu aplikacji, `update.channel` w `settings.json`, domyślnie `release`. Na kanale `release` Updater działa jak dziś. Na kanale `prerelease` Updater oferuje najwyższą wersję wyższą od własnej spośród wydań bez `draft`, także oznaczonych `prerelease`. Decyzja użytkownika (2026-12-03): powrót z `prerelease` na `release` nie cofa wersji; instancja zostaje na prerelease, aż wyjdzie wyższy release. Dziś Updater pyta `releases/latest` (GitHub nie zwraca tam prerelease) i odrzuca każdy prerelease (`UpdateOffer.Decide`), a `release.yml` już oznacza tagi z `-` jako prerelease. Zmiana dotyczy AD-17. Przed buildem Winston (`bmad-architecture`) aktualizuje AD-17. Przełącznik kanału w UI ustawień zostaje w initiative-shell-moonlight-settings.

## Requirements

1. **Klucz `update.channel` w configu**
   **Given** `settings.json` z `update.channel` równym `release`, `prerelease` albo bez tego klucza
   **When** walidacja configu go czyta
   **Then** wartości `release` i `prerelease` przechodzą, a brak klucza daje `release`
   **And** każda inna wartość (inna niż te dwie, pusta, inna wielkość liter) nie przechodzi walidacji, z komunikatem o błędzie ścieżki `$.update.channel`
2. **Kanał `release` jak dziś**
   **Given** kanał `release` (jawnie albo domyślnie)
   **When** Updater sprawdza aktualizację
   **Then** pyta `releases/latest` i odrzuca `draft` i `prerelease` z tymi samymi powodami co dziś
   **And** istniejące testy `UpdateOffer`, `UpdateEndpoint` i Updater przechodzą bez zmiany asercji
3. **Kanał `prerelease` oferuje prerelease**
   **Given** kanał `prerelease` i lista wydań z prerelease wyższym od bieżącej wersji
   **When** Updater decyduje o ofercie
   **Then** oferuje najwyższą wersję wyższą od bieżącej spośród wydań bez `draft`, także oznaczonych `prerelease`
   **And** `draft` nie jest oferowany na żadnym kanale
4. **Wyższy release wygrywa z niższym prerelease**
   **Given** kanał `prerelease`, wydania `v1.2.0-rc1` (prerelease) i `v1.2.0` (release), bieżąca wersja niższa od obu
   **When** Updater decyduje o ofercie
   **Then** oferuje `v1.2.0`, według porządku wersji `VersionOrder`
   **And** gdy bieżąca wersja jest wyższa od wszystkich wydań, oferty nie ma (`notNewer`)
5. **Zmiana kanału nie cofa wersji**
   **Given** instancja na prerelease `1.3.0-rc1` po zmianie kanału na `release`
   **When** Updater sprawdza aktualizację
   **Then** oferuje tylko release wyższy od `1.3.0-rc1`; nie oferuje niższego release i nie cofa wersji
6. **Reszta reguł oferty bez zmian**
   **Given** wydanie spełniające kanał
   **When** Decide sprawdza je dalej
   **Then** tag `v<wersja>`, lista wersji odrzuconych (`rejected`), obecność zip i `.sha256` oraz dozwolony adres zasobu (`IsAllowedAsset`) działają jak dziś, na obu kanałach
7. **Testy bez sieci**
   **Given** atrapa API z override `MEDIASTATION_UPDATE_API` (pętla zwrotna)
   **When** testy Updatera biegną na obu kanałach
   **Then** Updater sięga po właściwy adres kanału (lista wydań dla `prerelease`) i żaden test nie łączy się z GitHubem
8. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `dotnet build -c Release` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowe testy kryteriów 1, 3 i 4 padają na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzą po zmianie

## Verify

- `dotnet build -c Release`: bez błędów.
- `dotnet test --filter "Category!=Desktop"` raz: zielone. Czerwone testy bez Win32 i bez sieci: na kanale `prerelease` `UpdateOffer.Decide` oferuje nowszy prerelease (na starej logice zwraca `prerelease`, asercja „jest oferta” pada); wyższy release wygrywa z niższym prerelease; `draft` nie jest oferowany; na kanale `release` i bez klucza prerelease nadal jest odrzucany; nieznana wartość `update.channel` nie przechodzi walidacji configu. Gdy kanał wymaga nowego parametru `Decide` albo nowego typu, plan dodaje na bazie minimalny stub (parametr z domyślnym `release`, enum kanału), żeby asercje padały na starej logice, a nie kompilacja. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Test przykładowych configów: `tools/samples/config/settings.json` przechodzi walidację, a nowy plik w `tools/samples/config/invalid` z nieznaną wartością `update.channel` jest odrzucony.
- Aktualizacja instancji na UM760 z prawdziwego prerelease: `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: domyślny kanał `release`, weryfikacja `.sha256`, lista wersji odrzuconych i rollback, bramka `UpdateGate`, ochrona adresów zasobów (`IsAllowedAsset`), `release.yml`.
- Poza zakresem: przełącznik kanału w UI ustawień (initiative-shell-moonlight-settings), cofanie wersji, tokeny GitHub.

## References

- parent — _bmad-output/backlog/backlog.md
- source — src/MediaStation.Core/Update/UpdateOffer.cs
- source — src/MediaStation.Core/Update/UpdateEndpoint.cs
- source — src/MediaStation.App/Update/Updater.cs
- source — src/MediaStation.Core/Config/Settings.cs
- source — .github/workflows/release.yml
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-17

## Notes

- Decision: bilet w backlogu, bez epiku, `hitl: false`; budowany przed initiative-shell-moonlight-settings (decyzja użytkownika, 2026-12-03).
- Entry condition: build startuje po tym, jak Winston (`bmad-architecture`) zaktualizuje AD-17. AD ma rozstrzygnąć (z opisu): klucz `update.channel` (`release` albo `prerelease`, domyślnie `release`), regułę oferty na kanale `prerelease` (najwyższa wersja wyższa od własnej spośród wydań bez `draft`), brak cofania wersji po powrocie na `release`, oraz źródło listy wydań dla kanału `prerelease` (dziś `releases/latest` nie zwraca prerelease). Ten refine nie zmienia architektury (auto, 2026-12-03).
- Decision: walidacja przyjmuje tylko dokładne `release` i `prerelease`, bez zmiany wielkości liter, jak inne klucze configu (auto, 2026-12-03).
- Decision: kryterium 7 wymaga, by atrapa API obsługiwała adres listy wydań; kształt adresu (`releases` z `per_page`) ustala AD-17 (auto, 2026-12-03). Strona ma limit; ile wydań Updater czyta, rozstrzyga AD-17.
- Decision: ryzyko `medium`: zła reguła oferuje instancji na UM760 niewłaściwą wersję, ale rollback i lista odrzuconych zostają (auto, 2026-12-03). Sprawdzenie ponad kryteria: test kryterium 5 (brak cofnięcia wersji).
- Decision: UX nie wymaga zmiany; przełącznik w UI jest poza zakresem (auto, 2026-12-03).
- Aktualizacja instancji na UM760 z prawdziwego prerelease: best-effort; w planie `not-applicable`, powód `live checks off`.
