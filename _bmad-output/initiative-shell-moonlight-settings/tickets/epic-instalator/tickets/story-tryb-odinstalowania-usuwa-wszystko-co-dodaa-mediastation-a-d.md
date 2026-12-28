---
id: 3
type: story
title: "Tryb odinstalowania usuwa wszystko, co dodała MediaStation, a dane tylko na życzenie"
parent: epic-instalator
covers: [E06-REQ-06, E06-REQ-07, E06-REQ-08]
invariants: [INV-7, INV-8]
after: [2]
refined: true
hitl: false
risk: high
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
tracker_id: "MED-233"
remote: "nimbalyst://MED-233"
tracker_status: backlog
---

# Tryb odinstalowania usuwa wszystko, co dodała MediaStation, a dane tylko na życzenie

## Description

`MediaStation.exe --unregister [--delete-data] [--result-file <plik>]` sprząta po MediaStation (AD-32). Okno z biletu 6.4 wywołuje ten tryb i pokazuje jego wynik. Katalogi wersji i wpis „Aplikacje” usuwa potem Inno. Bilet zamyka DW-611.

## Requirements

- **E06-REQ-06 — Zamknięcie:** WHEN `--unregister` startuje, MediaStation shall wykonać `--shutdown`, a potem zamknąć Edge z profilami MediaStation i klienta Moonlight prośbą o zamknięcie okna i po 10 s końcem procesu.
- **E06-REQ-06 — Cudze programy:** MediaStation shall nie zamykać programów Windows z kafelków ani Edge spoza `profiles\`.
- **E06-REQ-06 — Usunięcie:** MediaStation shall usunąć zadanie, skrót, logi i `staging\`; przy odmowie (E06-REQ-07) logi i `staging\` shall zostać.
- **E06-REQ-06 — Druga próba:** IF `--shutdown` się nie uda, THEN MediaStation shall skończyć się kodem 21 i niczego nie usunąć; IF rzeczy do usunięcia już nie ma, THEN shall uznać ją za usuniętą; każdy nieudany krok po `--shutdown` shall dać kod 23.
- **E06-REQ-06 — Pliki programu:** MediaStation shall nie usuwać `install.json`, plików programu ani wpisu „Aplikacje”.
- **E06-REQ-06 — Klucz:** WHEN `--shutdown` się skończy, MediaStation shall usunąć kontener `MediaStation.MoonlightClient`, także bez `--delete-data`, i nie przeglądać innych kluczy (DW-611).
- **E06-REQ-07 — Bez wyboru:** WHEN `--unregister` biegnie bez `--delete-data`, MediaStation shall zostawić `config\`, `data\` i `profiles\`.
- **E06-REQ-07 — Z wyborem:** WHEN biegnie z `--delete-data`, MediaStation shall usunąć tylko znane nazwy w data root z listy w Core, tej samej, której używa AD-17.
- **E06-REQ-07 — Linki:** IF w data root stoi link albo junction, THEN MediaStation shall usunąć sam link.
- **E06-REQ-07 — Odmowa:** IF data root to katalog dysku albo profil użytkownika, THEN MediaStation shall niczego w nim nie usuwać, także bez `--delete-data`, razem z `logs\` i `staging\`, skończyć resztę pracy, skończyć się kodem 23 i zapisać fakt `dataRefused=1`, bez folderu.
- **E06-REQ-08 — Plik:** IF pliku nie da się usunąć, THEN MediaStation shall skończyć resztę, skończyć się kodem `UnregisterIncomplete` (23) i zapisać fakt `leftFolder` według AD-32.
- **E06-REQ-08 — Kontener:** IF kontenera nie da się usunąć, THEN MediaStation shall zapisać `warn moonlightKeySweepFailed` z `at: uninstall`, skończyć się kodem 23 i zapisać fakt `keyContainerLeft=1`, bez folderu.
- **E06-REQ-08 — Przekazanie:** WHEN `--unregister` dostaje `--result-file <plik>`, MediaStation shall zapisać w nim tuż przed końcem, przy kodzie 0 i 23, fakty z tabeli AD-32 („Fakty dla ostatniego okna”), tylko te, które zaszły; IF zapis się nie uda, THEN kod wyjścia shall się nie zmienić.
- **E06-REQ-08 — Kilka naraz (UX-48):** IF zajdzie więcej niż jeden przypadek, THEN MediaStation shall zapisać każdy z nich.

## Invariants & Boundaries

- Binding invariants: `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: dane Moonlight, WebView2 Runtime, sprzątanie klucza po odczycie i przy starcie (bilet 3.3).
- Poza biletem: pytanie i ostatnie okno (6.4).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E06-REQ-06 | zaślepki procesów: okno słucha i nie słucha | prośba, po 10 s koniec; obcy proces żyje | test L1 ze sztucznym czasem |
| E06-REQ-06 (DW-611) | kontener o testowej nazwie z przedrostkiem `MediaStation.` | kontenera nie ma | test L1 |
| E06-REQ-07 | data root z obcym plikiem i junction na zewnątrz | bez wyboru dane zostają; z wyborem obcy plik i cel junction zostają | test L1 na folderze tymczasowym |
| E06-REQ-06 | `--shutdown` się nie udaje | kod 21, nic nie usunięte | test L1 |
| E06-REQ-06 | dwa biegi po sobie; bieg po przerwaniu po każdym kroku | brak rzeczy nie jest błędem; drugi bieg kończy pracę | test L1 |
| E06-REQ-07 | data root równy profilowi użytkownika (szew); z `--delete-data` i bez | nic w nim nie znika, także `logs\` i `staging\`; kod 23, `dataRefused=1`, bez folderu | test L1 |
| E06-REQ-08 | plik otwarty; kontener nie do usunięcia | reszta usunięta, kod 23; `leftFolder` dla pliku, `keyContainerLeft=1` bez folderu dla kontenera | test L1 |
| E06-REQ-08 | plik i kontener nie do usunięcia naraz; odmowa i kontener naraz | oba fakty w pliku wyniku | test L1 |
| E06-REQ-08 | plik w `logs\` i w `staging\` nie do usunięcia, bez `--delete-data` | `leftFolder` to `logs\`, nie data root | test L1 |
| E06-REQ-08 | pliku wyniku nie da się zapisać; polskie litery w ścieżce | kod wyjścia bez zmian; ścieżka cała w UTF-8 | test L1 |

Verify: testy na folderze tymczasowym pokazują oba tryby; żaden nie dotyka prawdziwych danych, zadania ani kontenera produktu.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32, AD-29, AD-17)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#odinstalowanie

## Notes

- Kształt przekazania jest w AD-32, „Fakty dla ostatniego okna”.
- Po zmianie oznacz DW-611 jako zamknięty w `deferred-work.md`.
- Klienta Moonlight i profile Edge zmieniają też bilety 3.6 i 3.12. Bilet scalany później dopasowuje się.
- Kontrola ponad kryteria (ryzyko `high`): osobny przegląd kodu usuwania, bo błąd kasuje dane użytkownika.
