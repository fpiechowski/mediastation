---
id: 7
type: story
title: "Lista programów pokazuje i uruchamia także programy ze Sklepu"
parent: epic-wlasne-kafelki
covers: [E02-REQ-17]
okrs: [OKR-1]
invariants: [INV-1, INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - tools/probe-tiles.ps1
  - src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs
  - src/MediaStation.App/Hosts/Programs/ProgramRules.cs
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
after: [6, '1.3']
refined: true
hitl: false
risk: medium
tracker_id: "MED-201"
remote: "nimbalyst://MED-201"
tracker_status: in-progress
---

# Lista programów pokazuje i uruchamia także programy ze Sklepu

## Description

Program ze Sklepu jest na liście, ma kafelek i MediaStation rozpoznaje jego okno. Okno należy zwykle do procesu `ApplicationFrameHost`, a nie do uruchomionego programu, więc MediaStation szuka go po `AppUserModel.ID` (AUMID). Sonda kafelków na UM760 to potwierdziła (fakty w Notes).

## Requirements

- **E02-REQ-17 — Lista:** WHEN pozycja `shell:AppsFolder` nie ma ścieżki `exe`, a jej nazwa parsowania ma kształt `<rodzina pakietu>!<id>`, App shall pokazać ją na liście programów.
- **E02-REQ-17 — Pierwszeństwo `exe`:** App shall zapisać pozycję z istniejącą pełną ścieżką `exe` jako `program: { exe, args }`, jak dziś.
- **E02-REQ-17 — Klucz i ikona:** App shall liczyć `programKey` programu ze Sklepu z samego AUMID i dawać mu ikonę tą samą drogą co programom z `exe`.
- **E02-REQ-17 — Zapis:** WHEN użytkownik wybierze program ze Sklepu, MediaStation shall zapisać w `ownApps` wpis `type: native` z `program: { aumid }`.
- **E02-REQ-17 — Ten sam kafelek:** Core shall uznać program ze Sklepu za obecny w kafelku, gdy AUMID są równe bez różnicy wielkości liter.
- **E02-REQ-17 — Start:** WHEN użytkownik otworzy kafelek, NativeAppHost shall uruchomić program przez `IApplicationActivationManager.ActivateApplication`.
- **E02-REQ-17 — Okno:** NativeAppHost shall wybrać widoczne okno o AUMID wpisu albo okno z drzewa procesów pid z aktywacji.
- **E02-REQ-17 — Ukryta ramka:** NativeAppHost shall nie zgłaszać okna, które jest `cloaked` i nie jest zminimalizowane.
- **E02-REQ-17 — Proces:** NativeAppHost shall podać pid z aktywacji jako `rootPid` w `AppWindowAttached`.
- **E02-REQ-17 — Otwarty program:** WHEN program ze Sklepu działa przed otwarciem kafelka, NativeAppHost shall zgłosić jego istniejące okno.
- **E02-REQ-17 — Zamknięcie:** WHEN MediaStation zamyka kafelek, NativeAppHost shall wysłać `WM_CLOSE` do okna, a po terminie zakończyć drzewo procesów `rootPid`.
- **E02-REQ-17 — Cudze procesy:** NativeAppHost shall nigdy nie kończyć procesu `ApplicationFrameHost`.
- **E02-REQ-17 — Koniec programu:** WHEN okno zniknie, bo program się skończył, MediaStation shall pokazać kafelek według reguły E02-REQ-18.
- **E02-REQ-17 — Powrót:** WHEN użytkownik naciśnie Home i otworzy kafelek drugi raz, MediaStation shall pokazać to samo okno bez drugiego startu.
- **E02-REQ-17 — Administrator:** NativeAppHost shall czytać `elevated` z tokenu procesu `rootPid`, a nie z `ApplicationFrameHost`.
- **E02-REQ-19 — Brak programu:** IF `shell:AppsFolder` nie ma AUMID wpisu, THEN MediaStation shall pokazać „Niedostępne” z powodem `programMissing`.
- **E02-REQ-21 — Błąd startu:** IF `ActivateApplication` zwróci błąd albo okno nie pojawi się w terminie, THEN NativeAppHost shall zgłosić nieudany start i zapisać jeden wpis `warn`.
- **E02-REQ-10 — Log:** MediaStation shall nie zapisywać w logu tytułu okna.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-5`, `INV-8`
- Must not change: wpisy `program: { exe, args }`, ich klucze, adopcja (AD-10) i komunikat `programs` (cztery pola). Shell nie dostaje AUMID ani ścieżki.
- MediaStation nie maksymalizuje okna programu, tak samo jak przy programie z `exe`. Sonda widziała okno 2436×1915 przy monitorze 3840×2160.
- Poza biletem: adopcja działającego programu ze Sklepu przy starcie MediaStation. `ProbeExisting` dla wpisu z `aumid` nic nie zgłasza (Open question niżej).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| Lista | pozycje: AUMID pakietu bez `exe`, program z `exe` i AUMID, adres, odinstalowanie, AUMID bez `!` | na liście pierwsze dwie; druga ma `exe`; dwa odczyty dają te same klucze | App, zapisane dane listy |
| Zapis i `tileAppId` | `addProgram`, `setProgram` `exe`↔`aumid`, AUMID inną wielkością liter, ponowny odczyt pliku | `program: { aumid }`; właściwy `tileAppId`; kafelek zostaje po restarcie | Core, Preferences, Orchestrator |
| Okno | ramka `ApplicationFrameWindow` z AUMID i obcym pid; ramka ukryta; okno bez AUMID w drzewie pid; obca ramka z innym AUMID | wybrane: pierwsze i trzecie przypadki; dwa pozostałe nie | NativeAppHost z fałszywym `IWindowApi` i zaślepką aktywacji |
| Start i błąd | HRESULT błędu; brak okna; istniejące okno; drugi start | jeden `warn` i `Failed`; to samo okno | NativeAppHost ze szwem |
| Zamknięcie | Stop, także gdy okno nie reaguje na `WM_CLOSE` | zakończone tylko drzewo `rootPid` | NativeAppHost ze szwem procesów |
| Brak i administrator | AUMID spoza listy; token `rootPid` i token procesu ramki różne | `programMissing`; `elevated` z `rootPid` | AvailabilityPort, host ze szwem |
| Komunikat | lista z programem ze Sklepu | cztery pola, bez AUMID | test kontraktu |

Verify: testy .NET z filtrem `Category!=Desktop` i `npm test` przechodzą. Dane testowe powtarzają kształt z raportu sondy (Notes), bez danych z komputera. Test nowego zachowania ma przed zmianą czerwoną asercję, nie błąd kompilacji (np. `PreferencesReader` odrzuca dziś `program: { aumid }`). Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760 i w akceptacji epiki: dodać program ze Sklepu, otworzyć, Home, otworzyć drugi raz, zamknąć.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Program Windows”, „Okno programu ze Sklepu”, „Stan Niedostępne”; AD-26 „Komunikat `programs`”; AD-15; AD-24; AD-10)

## Notes

- Decision (2026-12-26 (auto), Sofia, ran on ALDER): raport sondy (UM760, 2026-12-26, Windows 10.0.26300, wszystkie kroki PASS) potwierdza założenie AD-31. Dla programu testowego (Kalkulator): `ActivateApplication` zwraca `0x00000000` i pid; okno po ok. 260 ms; klasa `ApplicationFrameWindow`, proces `ApplicationFrameHost`, inny pid; właściwość okna `AppUserModel.ID` równa żądanej; okno wewnętrzne (CoreWindow) ma pid z aktywacji; okno bez właściciela, na wierzchu, nie zakrywa monitora; po zakończeniu procesu z aktywacji okno znika.
- Decision (2026-12-26 (auto), Sofia): sonda zmierzyła jeden program i nie mierzyła minimalizacji ani powrotu. Dlatego E02-REQ-17 „Powrót” sprawdza best-effort UM760 i akceptacja epiki.
- Decision (2026-12-26 (auto), Sofia): okno programu z pakietu bez ramki `ApplicationFrameHost` może nie mieć AUMID, więc wybór obejmuje też drzewo procesów.
- Decision (2026-12-26 (auto), Sofia): bilet dopisuje `[zbudowane, ticket 2.7, <data> (auto)]` w AD-31 i zdejmuje przy tym punkcie znacznik założenia.
- Open question: czy MediaStation po restarcie ma przejmować działający program ze Sklepu (AD-10 ma regułę tylko dla `exe` i argumentów)? Należy do Winstona. Bilet tego nie buduje.
