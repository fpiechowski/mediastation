---
title: 'Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?'
type: chore
ticket: '1'
created: '2026-12-27'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/tickets/spike-czy-inno-setup-7-1-1-odda-kod-wyjscia-trybu-i-przyjmie-pole.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E06-REQ-12, INV-8

**Problem:** AD-32 zakłada, że skrypt Inno Setup 7.1.1 czyta kod wyjścia z `Exec` i że odinstalowanie przyjmie własne pole wyboru. Bilet 6.4 nie może wybrać okna z pytaniem, dopóki nikt tego nie sprawdził.

**Approach:** Repo dostaje przypiętą wersję Inno, skrypt, który pobiera i sprawdza kompilator, oraz powtarzalną cichą próbę z zaślepką. Wynik, decyzja `(auto)` i przepis dla biletu 6.4 trafiają do `## Notes` biletu 6.1.

## Boundaries & Constraints

**Always:**
- INV-8: Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.
- Próba biegnie tylko cicho (`/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`), bez praw administratora i bez okna na pulpicie.
- Każdy bieg ma własny AppId `MediaStationInnoTrial-<guid>` i własny folder `%TEMP%\mediastation-inno-trial-<guid>`. Procesy potomne dostają `TEMP` i `TMP` w tym folderze.
- Skrypt usuwa tylko to, co sam utworzył: swój klucz `HKCU`, swój folder i procesy z tego folderu. Sprząta w `finally`, także po błędzie.
- Kompilator pochodzi tylko z adresu w `inno.json`. Skrypt sprawdza SHA-256 przed uruchomieniem pliku.
- Testy, które potrzebują kompilatora albo sieci, stoją poza bramką. Bramka nie dostaje nowego kroku.

**Never:**
- Instalacja, odinstalowanie albo zmiana prawdziwej MediaStation, jej zadania, skrótu, wpisu i danych. Próba nie tworzy żadnego zadania ani skrótu.
- Pokazanie okna: `ShowModal`, `/SILENT`, bieg bez przełącznika ciszy, uruchomienie `ISIDE.exe`.
- Prawdziwy skrypt instalatora, teksty, języki i `package.ps1` (bilet 6.4). Workflow i próba na runnerze (bilet 6.5). Tryby `MediaStation.exe` (bilety 6.2 i 6.3).
- Zmiana `src/`, architektury, UX, epiki i innych biletów. Potrzebna zmiana idzie pod `Open` handoffu.
- `git push`, tag, sekret, żywy bieg, plik kompilatora w repo.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E06-REQ-12 a | Kod przy instalacji | Zaślepka kończy się kodem 0, 20, 21, 22, 23 (pięć biegów) | `Exec` daje `True`, a zapisany kod jest równy zadanemu | Inny kod: `FAIL` z nazwą fazy i oboma kodami |
| E06-REQ-12 b | Kod przy odinstalowaniu | Te same pięć kodów | Jak wyżej; zaślepka biegnie z `{app}` przed usunięciem plików | Jak wyżej |
| E06-REQ-12 c | Pole puste | Odinstalowanie bez `/tick=1` | Formularz powstaje; pole ma wartość domyślną 0 i odczyt 0; `Visible` = 0 | Wyjątek w formularzu: brak linii wyniku, `FAIL` |
| E06-REQ-12 d | Pole zaznaczone przez skrypt | Odinstalowanie z `/tick=1` | Odczyt 1 | Jak wyżej |
| E06-REQ-12 e | Jedno pytanie | Po instalacji skrypt zmienia `UninstallString` | Wpis kończy się na `/SILENT`; po odinstalowaniu klucza nie ma | `FAIL` |
| INV-8 a | Zła suma | Plik inny niż w `inno.json` | Kod 1; tekst podaje oczekiwaną i znalezioną sumę; folder docelowy nie powstaje; plik nie biegnie | Pobrany plik znika |
| INV-8 b | Obcy adres | `url` spoza `https://github.com/jrsoftware/issrc/releases/download/` | Kod 1 przed pobraniem | Tekst podaje powód |
| INV-8 c | Czysta maszyna | Koniec próby, także po błędzie | Nie ma klucza próby, folderu próby ani procesu z tego folderu | Pozostałość: `FAIL` z jej ścieżką |

</intent-contract>

## Code Map

- `%TEMP%\mediastation-briefs\6.1-plan-probe\src\trial.iss` i `stub.cs` -- działający wzór z etapu planu, poza repo. Przenieś go. Gdy folderu nie ma, odtwórz go z Design Notes.
- `tools/install.ps1` -- wzór stylu: nagłówek z pomocą, `Stop-Install` (powód na stderr, kod 1), zgodność z 5.1 i 7. Bez zmian.
- `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- wzór testu skryptu: `[Theory]` dla `pwsh` i `powershell`, folder tymczasowy, limit czasu, `FindRepoRoot`. Bez zmian.
- `tools/check-checks-module.ps1`, `tools/run-all-check-selftests.ps1` -- czytają tylko pliki w korzeniu `tools/` i w folderach `check-*`, więc `tools/installer/` ich nie dotyczy. Bez zmian.
- `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` -- kompiluje zaślepkę; jest w Windows 11. `Add-Type` w pwsh 7 nie daje pliku exe.
- Bilet 6.1, `## Notes` -- miejsce wyniku.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/installer/inno.json` -- dodaj pola `version`, `url`, `sha256` z wartościami z Design Notes -- jedno miejsce wersji dla biletów 6.4 i 6.5.
- [ ] `tools/installer/get-inno.ps1` -- dodaj skrypt z `-Destination`, `-PinFile` (domyślnie `inno.json` obok) i `-PackageFile` (lokalny plik zamiast pobrania) -- kolejno: sprawdza pola i adres, odmawia przy niepustym `-Destination`, pobiera do nowego folderu `%TEMP%\mediastation-inno-<guid>`, sprawdza SHA-256, rozpakowuje w trybie przenośnym, sprawdza `ISCC.exe`. Na stdout podaje tylko ścieżkę `ISCC.exe`. Błąd daje kod 1 i `get-inno: <reason>` na stderr. Folder pobrania znika w `finally`. Zgodność z 5.1 i 7.
- [ ] `tests/MediaStation.Core.Tests/InnoPinScriptTests.cs` -- dodaj testy wierszy INV-8 a i b w obu powłokach oraz test pól prawdziwego `inno.json` (wersja 7.1.1, adres z `is-7_1_1`, suma z 64 małych cyfr szesnastkowych) -- to dowód kryterium 3 w bramce, bez sieci i bez kompilatora.
- [ ] `tools/installer/trial-stub.cs`, `tools/installer/trial-inno.iss` -- przenieś wzór z próby; AppId przychodzi z `/D` -- zaślepka jest programem bez konsoli, jak `MediaStation.exe`.
- [ ] `tools/installer/trial-inno.ps1` -- dodaj próbę: `get-inno.ps1`, kompilacja zaślepki i instalatora, pięć biegów instalacji i odinstalowania, sprawdzenie macierzy, sprzątanie -- wypisuje `PASS <case>` albo `FAIL <case>: <detail>`, na końcu `TRIAL PASS (<n> checks)` i kod 0 albo `TRIAL FAIL` i kod 1. Każdy proces potomny ma limit 120 s. Wiersz d macierzy obejmuje co najmniej jeden bieg, wiersz c pozostałe.
- [ ] Bilet 6.1 (plik `spike-….md`), `## Notes` -- dopisz datę, `(auto)`, maszynę, wynik obu pytań, decyzję i przepis z Design Notes. Zmień tylko `## Notes`.
- [ ] Ten plan, `## Implementation Notes` -- zapisz wynik próby, co zostało na maszynie, i linie `note 2:`, `note 4:`, `note 5:` z Design Notes; podaj je też pod `Open` handoffu.

**Acceptance Criteria:**
- E06-REQ-12 (kryterium 1): WHEN biegnie `tools/installer/trial-inno.ps1`, próba shall wypisać `PASS` dla instalacji i odinstalowania z każdym z kodów 0, 20, 21, 22 i 23.
- E06-REQ-12 (kryterium 2): Bilet 6.1 shall mówić w `## Notes`, że bilet 6.4 buduje pole w oknie Inno, i podać dowód.
- E06-REQ-12 (kryterium 2): Bilet 6.1 shall nazwać w `## Notes` sprawdzenie `uninstall-window` z próby 6.5 dla tego, czego cichy tryb nie dowodzi.
- INV-8 (kryterium 3): IF suma pliku nie zgadza się z `inno.json`, THEN `get-inno.ps1` shall skończyć kodem 1 bez uruchomienia pliku.
- INV-8: WHEN próba się skończy, komputer shall nie mieć jej klucza `HKCU`, folderu ani procesu.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Przypięta wersja** (sprawdzono 2026-12-27, ran on ALDER, płyta `B760 Pro RS/D4`):
- `url`: `https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe`
- `sha256`: `8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0`
- Ta sama suma jest w pobranym pliku, w wydaniu GitHub i w pliku `.issig`. Podpis Authenticode: `Valid`, `Pyrsys B.V.`, czyli wydawca, którego podaje strona Inno.

**Rozpakowanie bez instalacji:** `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /PORTABLE=1 /DIR="<folder>"`. Tryb `/PORTABLE=1` jest w skrypcie wydania 7.1.1 (`isportable.iss`). Bez `/CURRENTUSER` instalator może poprosić o prawa administratora.

**Wynik próby z etapu planu** (2026-12-27, ALDER, cicho, zaślepka, bez zadania):

| Pytanie | Wynik |
| --- | --- |
| Kod z `Exec` przy instalacji i odinstalowaniu | 0, 20, 21, 22, 23: odczyt równy zadanemu w obu fazach |
| Pole w formularzu z `CreateCustomForm` w `InitializeUninstall` | powstaje bez pokazania; domyślnie 0; po zaznaczeniu przez skrypt odczyt 1 |
| `UninstallString` z `/SILENT`, zapisany w `ssPostInstall` | zostaje; po odinstalowaniu klucza nie ma |
| Kod `unins000.exe`, gdy zaślepka daje 23 | 0 |
| Koniec `unins000.exe` | po ok. 0,3 s; plik jeszcze istnieje, a folder znika po ok. 0,9 s |
| Stan komputera przed i po | 1118 wpisów (rejestr, menu Start, pulpit, `Programs`, zadania), zero różnic |

Kompilator, pobrany plik i foldery biegów są usunięte. Na maszynie został tylko folder `%TEMP%\mediastation-briefs\6.1-plan-probe\src` z dwoma plikami źródłowymi.

**Szkielet `trial-inno.iss`** (sedno, gdy wzoru nie ma):

```pascal
// [Setup] AppId={#TrialAppId}, DefaultDirName={param:trialroot}\app, SetupArchitecture=x64, PrivilegesRequired=lowest
Ok := Exec(ExpandConstant('{app}\stub.exe'), Params, '', SW_HIDE, ewWaitUntilTerminated, Code);
// InitializeUninstall: form without ShowModal
Form := CreateCustomForm(420, 200, False, False);
Box := TNewCheckBox.Create(Form); Box.Parent := Form;
First := Box.Checked; Box.Checked := ExpandConstant('{param:tick|0}') = '1';
// CurStepChanged(ssPostInstall): Exec, then RegWriteStringValue(HKCU, <uninstall key>, 'UninstallString', '"<unins000.exe>" /SILENT')
// CurUninstallStepChanged(usUninstall): Exec
```

Parametry (`trialroot`, `stubcode`, `tick`) działają w instalacji i w odinstalowaniu. Skrypt Inno dopisuje wyniki do pliku w folderze próby.

**Czekanie i sprzątanie:** `unins000.exe` uruchamia swoją kopię `_unins.tmp` i kończy się przed nią. Próba czeka więc na zniknięcie folderu `app` i procesów z folderu próby. Kopia zostaje w `is-*-uninstall.tmp` w `TEMP`, dlatego `TEMP` procesów potomnych leży w folderze próby.

**Porównanie całej maszyny** jest tylko informacją w wyniku skryptu, bo inne sesje zmieniają `%TEMP%` i zadania w tym samym czasie. `FAIL` dają tylko pozostałości z nazwą albo folderem próby.

**Decyzja (auto), 2026-12-27:** bilet 6.4 buduje pole w oknie Inno. `--unregister --ask` nie jest potrzebne.

**Przepis dla biletu 6.4** (przepisz do Notes):
1. Pytanie stoi w `InitializeUninstall`: formularz z `CreateCustomForm`, `TNewCheckBox` bez zaznaczenia, `ShowModal`. „Anuluj” zwraca `False`. `--unregister` z `--delete-data` albo bez biegnie w `usUninstall`, przed usunięciem plików.
2. Bez `/SILENT` Inno po tym formularzu zadaje jeszcze własne pytanie (`Setup.Uninstall.pas`, `msgConfirmUninstall`). E06-REQ-12 chce jednego pytania. Dlatego instalator zapisuje `UninstallString` z `/SILENT`, a formularz pokazuje się zawsze oprócz `/VERYSILENT`.
3. `UninstallSilent` jest prawdą dla `/SILENT` i `/VERYSILENT`, więc skrypt sprawdza sam parametr `/VERYSILENT`. `QuietUninstallString` dostaje `/VERYSILENT`; wtedy dane zostają.
4. Z `/SILENT` Inno nie pokazuje okna końcowego. Ostatnie okno z folderem danych pokazuje skrypt w `usDone`.
5. Kod `unins000.exe` nie oddaje kodu trybu. Kod 23 trafia do okna i do logu.
6. Bezpośrednie uruchomienie `unins000.exe` bez `/SILENT` da dwa pytania. Bilet 6.4 decyduje, co z tym robi.
7. `SetupArchitecture=x64`. Rozmiaru w `CreateCustomForm` nie skaluje się przez `ScaleX` i `ScaleY` (dokumentacja 7.1.1).

**Czego cichy tryb nie dowodzi:** wygląd okna, klawiatura, `ShowModal` w odinstalowaniu i brak drugiego pytania z `/SILENT` (to wynika tylko ze źródła). Sprawdza to krok `uninstall-window` próby 6.5 na runnerze: uruchamia polecenie z `UninstallString`, przez UI Automation znajduje dokładnie jedno okno z jednym pustym polem, zaznacza je, potwierdza i szuka `--delete-data` w logu trybu. Drugi raz sprawdza to użytkownik przy odbiorze na UM760.

**Linie dla innych biletów:**
- `note 2: wpis „Aplikacje” po aktualizacji: --register i App nie zmieniają UninstallString ani QuietUninstallString, które zapisał instalator (6.1).`
- `note 4: pole wyboru stoi w oknie Inno; przepis i pułapka drugiego pytania są w Notes biletu 6.1. Kompilator daje tools/installer/get-inno.ps1.`
- `note 5: próba ma krok uninstall-window (6.1); czeka na koniec _unins.tmp, a nie na unins000.exe, i czyta kod trybu z logu.`

## Verification

**Commands:**
- `dotnet test --filter "FullyQualifiedName~InnoPinScriptTests&Category!=Desktop"` -- expected: 0 błędów, bez sieci.
- `pwsh -NoProfile -File tools/installer/trial-inno.ps1`, całe wyjście w `%TEMP%\mediastation-briefs\6.1-dev-trial-<k>.log` -- expected: kod 0, `TRIAL PASS`. Wklej linie `PASS` do planu.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/installer/trial-inno.ps1` -- expected: jak wyżej.
- Po próbie: `Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall | Where-Object Name -match 'InnoTrial'` i `Get-ChildItem $env:TEMP -Filter 'mediastation-inno-*'` -- expected: brak linii.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; wyjście w `%TEMP%\mediastation-briefs\6.1-dev-test-<k>.log`.
- `git diff --stat ba01ba17e18d92be18e5b0801dedfd35091aac37` -- expected: tylko `tools/installer/`, `InnoPinScriptTests.cs`, bilet 6.1 i ten plan.
- Self-testy bramki przed bramką, bez mutexu: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS`.
- `Remove-Item Env:NO_COLOR -ErrorAction SilentlyContinue; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.1`, raz, w tle, z limitem co najmniej 90 min -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- Prawdziwe okno odinstalowania z polem wyboru, klawiaturą i jednym pytaniem: `not-applicable`, powód `live checks off`; sprawdza je krok `uninstall-window` próby 6.5 i odbiór epiki na UM760.

## Auto Run Result

Status: ready-for-dev

- Etap planu, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-27, na `ba01ba17e18d92be18e5b0801dedfd35091aac37`.
- Cicha próba z zaślepką potwierdziła oba założenia AD-32. Etap dev przenosi ją do repo i powtarza.
- Testów i bramki nie uruchomiono, bo etap planu nie zmienia kodu.
