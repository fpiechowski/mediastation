---
id: 1
type: spike
title: "Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?"
parent: epic-instalator
covers: [E06-REQ-12]
invariants: [INV-8]
after: []
refined: true
hitl: false
risk: high
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
tracker_id: "MED-231"
remote: "nimbalyst://MED-231"
tracker_status: in-progress
---

# Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?

## Description

Pytanie: czy instalator Inno Setup 7.1.1 może czytać kod wyjścia z `Exec` i pokazać w odinstalowaniu własne pole wyboru? To założenia z AD-32. Na odpowiedź czeka bilet 6.4.

## Approach

1. Pobierz dokładnie Inno Setup 7.1.1 i zapisz adres oraz SHA-256 w `tools/installer/inno.json`.
2. Rozpakuj kompilator do folderu spoza gita, bez praw administratora i bez wpisu w systemie.
3. Zbuduj próbny instalator z zaślepką, z osobnym AppId i folderem w `%TEMP%`.
4. Zaślepka kończy się zadanym kodem (0, 20, 21, 22, 23). Skrypt Inno zapisuje ten kod do pliku.
5. Uruchom instalację i odinstalowanie w trybie cichym. Nie otwieraj okna na pulpicie ALDER.
6. Sprawdź, czy okno odinstalowania z polem wyboru da się zbudować i odczytać bez jego pokazywania.
7. Zapisz wynik w Notes. Czas: jedna sesja.

## Acceptance Criteria

1. **Kod wyjścia:** instalacja i odinstalowanie odczytują każdy z kodów 0, 20, 21, 22 i 23.
   Verify: skrypt w `tools/installer/` i jego wynik w planie.
2. **Pole wyboru:** Notes mówią, czy bilet 6.4 buduje pole w oknie Inno, czy w `--unregister --ask` (AD-32), z dowodem.
   Verify: Notes tego biletu z datą i `(auto)`; to, czego nie dowiedzie tryb cichy, ma nazwany sposób sprawdzenia w próbie z biletu 6.5.
3. **Przypięta wersja:** skrypt odmawia, gdy SHA-256 pobranego pliku nie zgadza się z `inno.json`.
   Verify: test z zepsutym plikiem.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#odinstalowanie

## Notes

- Decision (2026-12-27 (auto), Sofia): spike nie instaluje MediaStation i nie czeka na push. Runner potwierdza odpowiedź w próbie z biletu 6.5.
- Assumption: kompilator Inno 7.1.1 da się rozpakować w trybie przenośnym (`/PORTABLE=1`). Gdy się nie da, spike zapisuje to i wybiera inny sposób bez praw administratora.
- Kontrola ponad kryteria (ryzyko `high`): po próbie w `HKCU` i w `%TEMP%` nie zostaje nic po próbnym instalatorze.

### Wynik spike'u (2026-12-27 (auto))

Próba `tools/installer/trial-inno.ps1` biegła cicho na ALDER (płyta `B760 Pro RS/D4`), z zaślepką i bez zadania. Wynik: `TRIAL PASS (37 checks)` w PowerShell 7.7.1 i w Windows PowerShell 5.1.

- Kod wyjścia: tak. Skrypt Inno czyta z `Exec` kody 0, 20, 21, 22 i 23 przy instalacji i przy odinstalowaniu.
- Pole wyboru: tak. Formularz z `CreateCustomForm` w `InitializeUninstall` przyjmuje `TNewCheckBox`. Pole jest domyślnie puste (0), a po zaznaczeniu przez skrypt daje 1. Formularz nie jest pokazany.
- Decision (2026-12-27 (auto)): bilet 6.4 buduje pole w oknie Inno. `--unregister --ask` nie jest potrzebne (AD-32).
- Dodatkowa próba z `Abort` (2026-12-27 (auto), Initiative Lead; źródło: Winston, AD-32): wynik pozytywny. Zaślepka kończy się kodem 21, a skrypt woła `Abort` w `CurUninstallStepChanged(usUninstall)`. Wtedy `unins000.exe` daje kod 1, a katalog, `unins000.exe`, `unins000.dat` i wpis w „Aplikacje” zostają. Krok `usDone` nie biegnie. Drugie odinstalowanie z kodem 0 usuwa wszystko.
- Przypięta wersja: `tools/installer/inno.json`. Kompilator daje `tools/installer/get-inno.ps1`; skrypt odmawia, gdy SHA-256 się nie zgadza. Suma jest równa sumie `digest`, którą GitHub podaje przy pliku wydania `is-7_1_1` (sprawdzone ponownie w przeglądzie, 2026-12-27). Przy zmianie wersji porównaj nową sumę z tym samym źródłem.

### Przepis dla biletu 6.4

Próba potwierdza kody z `Exec`, pole w formularzu bez pokazania, zachowanie `/SILENT` w `UninstallString` i działanie `Abort`. Punkty o oknie i o `/SILENT` wynikają z dokumentacji i ze źródła Inno. Gdy przepis i AD-32 różnią się, liczy się AD-32 (na `master` od 9e131e7e: okno błędu przed `Abort`, exe, którego nie da się uruchomić, `--result-file` i fakty dla ostatniego okna).

1. Pytanie stoi w `InitializeUninstall`: formularz z `CreateCustomForm`, `TNewCheckBox` bez zaznaczenia, `ShowModal`. „Anuluj” zwraca `False`. `--unregister` z `--delete-data` albo bez biegnie w `usUninstall`, przed usunięciem plików.
2. Bez `/SILENT` Inno po tym formularzu zadaje jeszcze własne pytanie (`Setup.Uninstall.pas`, `msgConfirmUninstall`). E06-REQ-12 chce jednego pytania. Dlatego instalator zapisuje `UninstallString` z `/SILENT`, a formularz pokazuje się zawsze oprócz `/VERYSILENT`.
3. `UninstallSilent` jest prawdą dla `/SILENT` i `/VERYSILENT`, więc skrypt sprawdza sam parametr `/VERYSILENT`. `QuietUninstallString` dostaje `/VERYSILENT`; wtedy dane zostają.
4. Z `/SILENT` Inno nie pokazuje okna końcowego. Ostatnie okno z folderem danych pokazuje skrypt w `usDone`, ale nie z `/VERYSILENT`.
5. Gdy odinstalowanie dochodzi do końca, `unins000.exe` daje 0 i nie oddaje kodu trybu. Kod 23 trafia do okna i do logu.
6. Przy kodzie innym niż 0 i 23 (AD-32), na przykład 21, skrypt woła `Abort` w `usUninstall`. Wtedy instalacja i wpis zostają, a `unins000.exe` daje kod różny od 0. Użytkownik może odinstalować ponownie. Najpierw sprawdź wynik `Boolean` z `Exec`. Gdy `Exec` daje `False`, program nie wystartował, a w kodzie stoi błąd Windows. Błędy 20–23 wyglądają wtedy jak kody trybu, a błąd 23 przepuściłby odinstalowanie. AD-32 każe wtedy zatrzymać odinstalowanie. Wyjątek: pliku exe nie ma.
7. Bezpośrednie uruchomienie `unins000.exe` bez `/SILENT` da dwa pytania. Bilet 6.4 decyduje, co z tym robi.
8. `SetupArchitecture=x64`. Rozmiaru w `CreateCustomForm` nie skaluje się przez `ScaleX` i `ScaleY` (dokumentacja 7.1.1).

### Czego cichy tryb nie dowodzi

Wygląd okna, klawiatura, `ShowModal` w odinstalowaniu i brak drugiego pytania z `/SILENT` (to wynika tylko ze źródła Inno). Sprawdza to krok `uninstall-window` próby z biletu 6.5 na runnerze: uruchamia polecenie z `UninstallString`, przez UI Automation znajduje dokładnie jedno okno z jednym pustym polem, zaznacza je, potwierdza i szuka `--delete-data` w logu trybu. Drugi raz sprawdza to użytkownik przy odbiorze na UM760.

Próba nie sprawdza też `Exec` z wynikiem `False`: exe, którego nie da się uruchomić, i brak exe (AD-32). Te dwa przypadki sprawdza bilet 6.4, gdy buduje te gałęzie.
