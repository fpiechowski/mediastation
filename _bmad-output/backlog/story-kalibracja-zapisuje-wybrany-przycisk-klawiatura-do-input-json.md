---
id: 4
type: story
title: "`--calibrate-input` zapisuje wybrany przycisk Klawiatura do input.json"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-8"
remote: "nimbalyst://MED-8"
tracker_status: in-progress
---

# `--calibrate-input` zapisuje wybrany przycisk Klawiatura do input.json

## Description

Po kalibracji przycisk pilota wybrany jako Klawiatura trafia do `input.json` bez ręcznej edycji: VK do `keys`, usage bez VK do `hid` (AD-8). Czysta funkcja zapisu istnieje i jest przetestowana (3.17, `KeyboardButtonMapping.Apply`), ale nie jest podpięta do trybu `--calibrate-input`, więc dziś mapowanie `0x000C:0x00CF` wpisuje się ręcznie. Osoba przy pilocie naciska wybrany przycisk, a kalibracja zapisuje wynik.

## Requirements

1. **Flaga wyboru przycisku**
   **Given** wywołanie `--calibrate-input --pick-keyboard`
   **When** parser CLI czyta argumenty
   **Then** wynik to tryb kalibracji z wyborem przycisku; `--calibrate-input` bez flagi działa jak dziś (60 s logowania, bez zapisu), a każda inna kombinacja daje `InvalidArguments`
2. **Pierwszy przycisk pilota jest zapisany**
   **Given** tryb z flagą i urządzenie `remote` w `input.json`
   **When** pierwszy przycisk pilota przychodzi jako raport HID Consumer (z VK albo bez)
   **Then** `input.json` ma `"0xNN": "keyboard"` w `keys` (przycisk z VK) albo `"0x000C:0x00CF": "keyboard"` w `hid` (przycisk bez VK), a proces kończy się kodem 0
   **And** poprzedni przycisk Klawiatura w tej sekcji jest zastąpiony, jak robi `KeyboardButtonMapping.Apply`
3. **Zapis jest bezpieczny**
   **Given** zapis z kryterium 2
   **When** plik jest zapisywany
   **Then** zapis jest atomowy (plik tymczasowy, potem podmiana), a poprzednia wersja zostaje jako kopia obok
   **And** wynik niezgodny ze schematem albo odmowa `Apply` (brak urządzenia, konflikt klucza) nie zmienia pliku, a proces kończy się nowym kodem niezerowym z powodem w logu
4. **Brak naciśnięcia**
   **Given** tryb z flagą
   **When** w ciągu `InputCalibration.DurationSeconds` (60 s) nie przyjdzie żaden przycisk pilota
   **Then** `input.json` się nie zmienia, a proces kończy się osobnym kodem niezerowym z powodem w logu
5. **Komunikat dla osoby przy pilocie to log**
   **Given** tryb z flagą
   **When** tryb startuje, zapisuje wynik albo kończy się porażką
   **Then** w logu jest jeden wpis na każde z tych zdarzeń (start z czasem oczekiwania, zapis z kluczem i sekcją, porażka z powodem); tryb nie ma okna ani dźwięku
6. **Deduplikacja usages (DW-24)**
   **Given** kalibracja, w której pilot trzyma dwa przyciski naraz
   **When** jeden z nich zostaje puszczony
   **Then** deduplikacja drugiego nie jest czyszczona: stan idzie per klucz VK→usage, nie globalnym resetem
7. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegnie `dotnet test --filter "Category!=Desktop"` (raz)
   **Then** testy parsera CLI, `StartDecision`, zapisu z kalibracji (na `InputCalibration` z fałszywym sinkiem i fałszywym zapisem pliku) i dedupe (kryterium 6) przechodzą
   **And** test dedupe i test zapisu padają na starej logice asercją z komunikatem (nie błędem kompilacji)

## Verify

- `dotnet build -c Release` i `dotnet test --filter "Category!=Desktop"` raz: zielone. Plan zapisuje nazwy czerwonych testów i komunikaty asercji; gdy test potrzebuje nowego typu, plan mówi, jak dostać czerwoną asercję (minimalny stub typu na bazie albo test przez istniejący interfejs).
- Symulator: raport HID Consumer wstrzyknięty do `InputCalibration` w teście (z VK i bez VK), bez prawdziwego pilota.
- Sprawdzenie z prawdziwym pilotem G20S Pro na donglu: `--calibrate-input --pick-keyboard`, przycisk asystenta zapisuje `"hid": { "0x000C:0x00CF": "keyboard" }`, a następny start aplikacji daje `action {kind: keyboard, source: remote}`. To wymaga sprzętu i osoby przy pilocie, więc w planie jest `not-applicable` (`live checks off`, brak sprzętu), a krok idzie do odbioru na UM760 jako best-effort.

## Boundaries

- Must not change: normalna praca InputHub, logi bez surowych kodów poza `--calibrate-input` (AD-13), dotychczasowy przebieg `--calibrate-input` bez nowej flagi.
- Must not add: tryb kalibracji z jednoczesnym hookiem LL i Raw Input klawiatury w jednym procesie (AD-8).
- Poza zakresem: okno lub dźwięk w trybie kalibracji; zapis innych akcji niż Klawiatura.

## References

- parent — none
- epic — _bmad-output/initiative-mediastation-mvp/tickets/epic-input/epic-input.md, Notes (decyzja o zamknięciu 2026-10-26), Done when 5
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-input/epic-input-um760-acceptance-3.md, Uwagi i werdykt
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-input/tickets/story-kalibracja-przycisk-klawiatura-takze-bez-vk-zapis-do-hid-plan.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8, AD-13
- source — src/MediaStation.Core/Input/KeyboardButtonMapping.cs, src/MediaStation.Core/Input/InputCalibration.cs, src/MediaStation.Core/Cli/CliArgs.cs, src/MediaStation.App/CompositionRoot.cs (`StartCalibration`)

## Notes

- Decision: zapis z kalibracji wypadł z zakresu epiki 3 przy odbiorze (zawężenie zatwierdzone przez użytkownika, 2026-10-26); to story je domyka.
- Decision: wybór przycisku to osobna flaga trybu kalibracji (np. `--calibrate-input --pick-keyboard`): kalibracja kończy się na pierwszym przycisku pilota przychodzącym jako raport HID Consumer, zapisuje go jako Klawiaturę i kończy z exit 0; bez flagi tryb działa jak dziś (logowanie przez 60 s, bez zapisu). (2026-10-26).
- Assumption: zapis idzie do `input.json` w `%LOCALAPPDATA%\MediaStation\config`, atomowo, z kopią poprzedniej wersji; wynik niezgodny ze schematem nie jest zapisywany (jak w `KeyboardButtonMapping`).
- Decision: ledger DW-24 (dedupe usages w kalibracji czyści wszystkie usages przy dowolnym key-up pilota; klucz VK→usage zamiast globalnego resetu) wchodzi do tej story, bo dotyka tego samego `InputCalibration` (refinement epiki 4, 2026-10-26).
- Decision: `hitl: false`. Notes nie zapisuje decyzji użytkownika, że buduje to story z nim; zapisuje tylko decyzję o zakresie. Zgodnie z „Agent tooling” w `AGENTS.md` flaga spada, a krok z prawdziwym pilotem idzie do `Verify` jako best-effort i do odbioru epiki na UM760 (auto, 2026-12-01).
- Decision: komunikat dla osoby przy pilocie to wpisy w logu, bez okna i dźwięku. Tryb nie ma UI, a dotychczasowa kalibracja też działa przez log; osoba sprawdza wynik w logu albo po kodzie wyjścia (auto, 2026-12-01). To zamyka dawne `Open question`.
- Decision: nowe kody wyjścia (brak naciśnięcia, odmowa zapisu) dopisuje się do słownika `ExitCode` z testem; wartości wybiera budujący, bez użycia `1` i `4` (auto, 2026-12-01).
- Uwaga: w backlogu leży osobny bilet `story-calibrate-input-dedupe-usages.md` (id 8) o tym samym DW-24. Ten refine go nie rusza; kryterium 6 tutaj i ten bilet nakładają się, więc Backlog Lead ma zbudować jedno z nich, a drugie zamknąć jako zbędne.
