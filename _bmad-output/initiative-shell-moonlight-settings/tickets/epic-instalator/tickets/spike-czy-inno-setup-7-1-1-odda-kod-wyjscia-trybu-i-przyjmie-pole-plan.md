---
title: 'Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?'
type: chore
ticket: '1'
created: '2026-12-27'
status: built
baseline_revision: '173f02d3259130b86c521403f59e30dad882530a'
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
- [x] `tools/installer/inno.json` -- dodaj pola `version`, `url`, `sha256` z wartościami z Design Notes -- jedno miejsce wersji dla biletów 6.4 i 6.5.
- [x] `tools/installer/get-inno.ps1` -- dodaj skrypt z `-Destination`, `-PinFile` (domyślnie `inno.json` obok) i `-PackageFile` (lokalny plik zamiast pobrania) -- kolejno: sprawdza pola i adres, odmawia przy niepustym `-Destination`, pobiera do nowego folderu `%TEMP%\mediastation-inno-<guid>`, sprawdza SHA-256, rozpakowuje w trybie przenośnym, sprawdza `ISCC.exe`. Na stdout podaje tylko ścieżkę `ISCC.exe`. Błąd daje kod 1 i `get-inno: <reason>` na stderr. Folder pobrania znika w `finally`. Zgodność z 5.1 i 7.
- [x] `tests/MediaStation.Core.Tests/InnoPinScriptTests.cs` -- dodaj testy wierszy INV-8 a i b w obu powłokach oraz test pól prawdziwego `inno.json` (wersja 7.1.1, adres z `is-7_1_1`, suma z 64 małych cyfr szesnastkowych) -- to dowód kryterium 3 w bramce, bez sieci i bez kompilatora.
- [x] `tools/installer/trial-stub.cs`, `tools/installer/trial-inno.iss` -- przenieś wzór z próby; AppId przychodzi z `/D` -- zaślepka jest programem bez konsoli, jak `MediaStation.exe`.
- [x] `tools/installer/trial-inno.ps1` -- dodaj próbę: `get-inno.ps1`, kompilacja zaślepki i instalatora, pięć biegów instalacji i odinstalowania, sprawdzenie macierzy, sprzątanie -- wypisuje `PASS <case>` albo `FAIL <case>: <detail>`, na końcu `TRIAL PASS (<n> checks)` i kod 0 albo `TRIAL FAIL` i kod 1. Każdy proces potomny ma limit 120 s. Wiersz d macierzy obejmuje co najmniej jeden bieg, wiersz c pozostałe.
- [x] Bilet 6.1 (plik `spike-….md`), `## Notes` -- dopisz datę, `(auto)`, maszynę, wynik obu pytań, decyzję i przepis z Design Notes. Zmień tylko `## Notes`.
- [x] Ten plan, `## Implementation Notes` -- zapisz wynik próby, co zostało na maszynie, i linie `note 2:`, `note 4:`, `note 5:` z Design Notes; podaj je też pod `Open` handoffu.

**Acceptance Criteria:**
- E06-REQ-12 (kryterium 1): WHEN biegnie `tools/installer/trial-inno.ps1`, próba shall wypisać `PASS` dla instalacji i odinstalowania z każdym z kodów 0, 20, 21, 22 i 23.
- E06-REQ-12 (kryterium 2): Bilet 6.1 shall mówić w `## Notes`, że bilet 6.4 buduje pole w oknie Inno, i podać dowód.
- E06-REQ-12 (kryterium 2): Bilet 6.1 shall nazwać w `## Notes` sprawdzenie `uninstall-window` z próby 6.5 dla tego, czego cichy tryb nie dowodzi.
- INV-8 (kryterium 3): IF suma pliku nie zgadza się z `inno.json`, THEN `get-inno.ps1` shall skończyć kodem 1 bez uruchomienia pliku.
- INV-8: WHEN próba się skończy, komputer shall nie mieć jej klucza `HKCU`, folderu ani procesu.

## Implementation Notes

Etap dev, 2026-12-27, ran on ALDER (płyta `B760 Pro RS/D4`), bez podagenta implementacji.

**Pliki:** `tools/installer/inno.json`, `get-inno.ps1`, `trial-stub.cs`, `trial-inno.iss`, `trial-inno.ps1`; `tests/MediaStation.Core.Tests/InnoPinScriptTests.cs`; `## Notes` biletu 6.1.

**Decyzje i niespodzianki:**

- Dodatkowa próba z `Abort` (2026-12-27 (auto), Initiative Lead przez Ticket Lead; źródło: Winston, AD-32, gałąź `arch-15`, ee739ae3): szósty cykl `trial-inno.ps1`, parametr `/abortonfail=1`. Wynik pozytywny: `unins000.exe` kod 1, katalog, `unins000.exe`, `unins000.dat` i wpis zostają, `usDone` nie biegnie, drugie odinstalowanie z kodem 0 usuwa wszystko.
- `trial-inno.ps1` szuka procesów jednym zapytaniem WMI (`Win32_Process`). Pierwsza wersja czytała `Path` z `Get-Process` dwa razy: proces, który kończył się w tym czasie, dawał błąd `null` (`6.1-dev-trial-1.log`), a bieg trwał ponad 2 min. Teraz trwa ok. 20 s.
- W PowerShell rzutowanie `[string]` z pustego potoku daje `$null`, a nie `''`. `Get-ResultLine` zwraca `"$line"` (`6.1-dev-trial-5.log`, `-6.log`).
- `get-inno.ps1` usuwa też `-Destination`, który sam utworzył, gdy rozpakowanie się nie uda. SHA-256 liczy przez .NET, bo `Get-FileHash` może nie załadować się w PowerShell 5.1 uruchomionym spod PowerShell 7.
- Test `InnoPinScriptTests` kompiluje przez `csc.exe` (.NET Framework) mały program jako paczkę. Kontrola dodatnia: przy dobrej sumie program biegnie, więc brak znacznika przy złej sumie dowodzi, że plik nie biegł. Kompilator Inno i sieć nie są potrzebne.
- Sprawdzenie, że próba widzi błąd (jednorazowo, `%TEMP%\mediastation-briefs\6.1-dev-mutation.ps1` na kopii `tools/installer`, `6.1-dev-trial-mutation.log`): zaślepka daje 5 zamiast 21, pole bez zaznaczenia w cyklu 23, błąd po instalacji w cyklu 22. Wynik: `FAIL install-exit-21`, `FAIL uninstall-exit-21`, `FAIL cycle-22`, `FAIL form-ticked-23`, `PASS clean`, kod 1; potem brak kluczy i folderów próby.

**Co zostało na maszynie:** nic po próbie i po kompilatorze (brak klucza `InnoTrial` w `HKCU`, folderów `mediastation-inno-*` i ich procesów). Porównanie całej maszyny w biegach próby: 0 różnic. W `%TEMP%\mediastation-briefs` zostały pliki robocze sesji: wzór `6.1-plan-probe\src`, logi `6.1-dev-*.log` i skrypty `6.1-dev-mutation.ps1`, `6.1-dev-mutex.ps1`.

**Linie dla innych biletów (przy scaleniu, `tickets.py note` odmawia):**

- note 2: wpis „Aplikacje” po aktualizacji: --register i App nie zmieniają UninstallString ani QuietUninstallString, które zapisał instalator (6.1).
- note 4: pole wyboru stoi w oknie Inno; przepis i pułapka drugiego pytania są w Notes biletu 6.1. Kompilator daje tools/installer/get-inno.ps1.
- note 5: próba ma krok uninstall-window (6.1); czeka na koniec _unins.tmp, a nie na unins000.exe, i czyta kod trybu z logu.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 30 findings — high 0, medium 2, low 22, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` Przepis 6.4 odbiega od AD-32 na `master` (9e131e7e: `Abort` przy kodzie innym niż 0 i 23, exe nie do uruchomienia, `--result-file`) — AD-32 potwierdza; punkt 6 przepisu poprawiony i dodane zdanie, że przy różnicy liczy się AD-32.
  - `[low]` `[patch]` Przepis nie chroni przed oknem przy `/VERYSILENT` — punkt 4 mówi teraz „nie z `/VERYSILENT`”; okno błędu przed `Abort` opisuje AD-32, do którego przepis odsyła.
  - `[low]` `[patch]` Próba przerywa przy każdym kodzie różnym od 0, a AD-32 idzie dalej przy 23 — warunek w `trial-inno.iss` pomija 23; cykle 0 i 23 dostają `/abortonfail=1`.
  - `[low]` `[patch]` `silent=` z formularza nie jest sprawdzane — próba porównuje całą linię z `silent=1`.
  - `[low]` `[reject]` Plan nie ma jeszcze wyniku próby — dotyczy planu, nie kodu; `## Auto Run Result` go dostaje.
  - `[low]` `[reject]` Plan ma nieaktualne części (pięć biegów, puste zadania, stary `Auto Run Result`) — dotyczy planu, nie kodu; Finalize je uzupełnia.
  - `[low]` `[reject]` Nic nie usuwa `[ZAŁOŻENIA Inno]` z AD-32 — intencja zabrania zmian architektury; idzie pod `Open` handoffu.
  - `[low]` `[patch]` Limit rozpakowania zabija tylko proces Setup, nie jego dziecko — `get-inno.ps1` zabija drzewo (`taskkill /T /F`) i czeka; test z pakietem, który wisi z dzieckiem.
  - `[low]` `[reject]` Nieudane rozpakowanie zostawia pliki w istniejącym pustym folderze — nagłówek skryptu obiecuje usunąć tylko folder, który sam utworzył, a kolejny bieg nazywa folder; poprawka to nowa gałąź.
  - `[low]` `[reject]` `-Destination` w repo nie jest odrzucany — trzeba by go tam podać celowo; próba używa `%TEMP%`; poprawka to nowa straż.
  - `[low]` `[reject]` Pobieranie bez limitu całkowitego w PowerShell 7.4+ i różne budżety czasu — próba ma limit 120 s i sprząta folder roboczy; ręczny bieg przerywa się Ctrl+C; poprawka to gałąź na wersję.
  - `[low]` `[reject]` Porównanie maszyny nie daje `FAIL` na obcy wpis — tak każe plan (inne sesje zmieniają maszynę); biegi pokazały 0 różnic i wypisują je jako `INFO`.
  - `[medium]` `[patch]` Brak testów ścieżek błędu `get-inno.ps1` (kod paczki, brak `ISCC.exe`, sprzątanie) — nowe teorie `A_failed_unpack_is_an_error_and_leaves_no_destination` w obu powłokach; sprawdzeń pól pinu i pliku w miejscu folderu nie dodano (błąd i tak daje kod 1 z powodem).
  - `[low]` `[patch]` (edge) Limit rozpakowania zostawia proces potomny — ta sama poprawka co wyżej.
  - `[low]` `[reject]` (edge) Częściowe pliki w istniejącym pustym folderze — jak wyżej.
  - `[low]` `[reject]` (edge) Zatrzymane pobieranie bez limitu — jak wyżej.
  - `[low]` `[reject]` (edge) `-Destination` w repo — jak wyżej.
  - `[false]` `[reject]` Pozostałość „MediaStation Inno trial” bez guid przejdzie sprawdzenie maszyny — `trial-inno.iss` nie ma `[Icons]` ani grupy w menu Start, a `DefaultDirName` leży w folderze próby.
  - `[low]` `[patch]` `schtasks.exe` biegnie bez limitu 120 s — idzie teraz przez `Invoke-Child`.
  - `[medium]` `[patch]` (verification gap) Żaden test nie wchodzi w nieudane rozpakowanie — te same nowe testy co wyżej.
  - `[low]` `[patch]` (verification gap) `Kill()` kończy tylko proces paczki — ta sama poprawka drzewa procesów.
  - `[low]` `[reject]` (intent) Pole sprawdzone bez pokazania okna — intencja zabrania okna; Notes nazywają to i dają kroku `uninstall-window` próby 6.5.
  - `[low]` `[reject]` (intent) „Jedno pytanie” nie zostało zaobserwowane — intencja zabrania biegu `/SILENT`; ten sam krok 6.5.
  - `[low]` `[patch]` (intent) Przepis mówi więcej, niż dowodzi próba — dodane zdanie, co potwierdza próba, a co dokumentacja i źródło.
  - `[false]` `[reject]` (intent) `-PinFile` i `-PackageFile` uruchamiają plik lokalny — suma i tak musi się zgadzać z pinem, który podaje wywołujący; domyślny bieg używa `inno.json`.
  - `[false]` `[reject]` (intent) Testy INV-8 nie pobierają — jedno sprawdzenie sumy stoi po obu gałęziach (pobranie i kopia), a sprawdzenie adresu przed nimi.
  - `[false]` `[reject]` (intent) Nowe testy w bramce potrzebują `csc.exe` — plan wyłącza z bramki tylko testy z kompilatorem Inno i siecią.
  - `[false]` `[reject]` (intent) Zaślepka nie dostaje `--unregister` — `Abort` zależy od kodu z `Exec`, nie od argumentów.
  - `[false]` `[reject]` (intent) Linia note 2 nie jest sprawdzana próbą — to wymaganie dla biletu 6.2, nie twierdzenie o tym buildzie.
  - `[low]` `[reject]` (intent) Surowe logi poza repo — plan zapisuje linie `PASS`.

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

Status: built

Etap dev, 2026-12-27, ran on ALDER (płyta `B760 Pro RS/D4`).

**Wynik:** Inno Setup 7.1.1 oddaje kod wyjścia z `Exec` (0, 20, 21, 22, 23 przy instalacji i odinstalowaniu) i przyjmuje pole wyboru w formularzu przy odinstalowaniu. Bilet 6.4 buduje pole w oknie Inno (auto). Dodatkowa próba: `Abort` przy kodzie 21 zostawia instalację (`unins000.exe` kod 1), a drugie odinstalowanie z kodem 0 usuwa wszystko.

**Pliki:**

- `tools/installer/inno.json`: przypięta wersja, adres i suma.
- `tools/installer/get-inno.ps1`: pobiera, sprawdza i rozpakowuje kompilator w trybie przenośnym.
- `tools/installer/trial-stub.cs`, `trial-inno.iss`, `trial-inno.ps1`: cicha próba z zaślepką.
- `tests/MediaStation.Core.Tests/InnoPinScriptTests.cs`: 17 przypadków dla `get-inno.ps1` i pliku przypięcia.
- Bilet 6.1, `## Notes`: wynik, decyzja i przepis dla biletu 6.4.

**Review (jeden przebieg, 30 znalezisk: high 0, medium 2, low 22, false 6):**

- Załatane (11 wierszy: medium 2, low 9; oba `medium` to ten sam brak testów nieudanego rozpakowania): testy nieudanego rozpakowania; zabijanie drzewa procesów po limicie; przepis zgodny z AD-32; „nie z `/VERYSILENT`”; `Abort` pomija kod 23; sprawdzenie `silent=1`; `schtasks.exe` z limitem; zdanie o tym, co próba potwierdza.
- Odłożone: nic (`deferred: []`, bez wpisu DW).
- Odrzucone `low` (13): brak wyniku i nieaktualne części planu (Finalize je uzupełnia; 2); `[ZAŁOŻENIA Inno]` zostają w AD-32 (intencja zabrania zmian architektury); częściowe pliki w istniejącym pustym folderze (skrypt usuwa tylko folder, który sam utworzył; 2); `-Destination` w repo (trzeba go tam podać celowo; 2); pobranie bez limitu całkowitego (próba ma limit 120 s; 2); obcy wpis nie daje `FAIL` (tak każe plan); pole bez pokazania okna i niezaobserwowane jedno pytanie (intencja zabrania okna i `/SILENT`; 2); surowe logi poza repo (plan zapisuje linie `PASS`).
- Odrzucone `false` (6): próba nie tworzy skrótów ani grupy, więc pozostałość bez guid nie powstaje; `-PackageFile` też sprawdza sumę; jedno sprawdzenie sumy i adresu stoi przed oboma źródłami pliku; plan wyłącza z bramki tylko testy z Inno i siecią; `Abort` zależy od kodu, nie od argumentów; note 2 to wymaganie dla biletu 6.2.

**Niezależny review: zalecany (`followup_review_recommended: true`).** Powód: dwa załatane wiersze `medium`, a do tego zachowanie, którego nie uruchamia żaden test, self-test ani symulator: odmowy `get-inno.ps1` przy braku pliku przypięcia, braku pola, złym zapisie sumy, pliku w miejscu `-Destination` i braku `-PackageFile`. Sprawdzone tylko raz ręcznie (`%TEMP%\mediastation-briefs\6.1-dev-refusals.ps1` i `.log`): 5 przypadków w obu powłokach, kod 1, nic nie powstaje.

**Weryfikacja** (kod z `9cef0934`; `0819ecf8` zmienia tylko ten plan):

| Polecenie | Commit | Wynik |
| --- | --- | --- |
| `dotnet test --filter "FullyQualifiedName~InnoPinScriptTests&Category!=Desktop"` | `9cef0934` | 17 passed, 0 failed; kod 8, bo `App.Tests` nie ma pasującego testu (`6.1-dev-test-filtered-2.log`) |
| `pwsh -NoProfile -File tools/installer/trial-inno.ps1` | `9cef0934` | kod 0, `TRIAL PASS (32 checks)` (`6.1-dev-trial-11.log`) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/installer/trial-inno.ps1` | `9cef0934` | kod 0, `TRIAL PASS (32 checks)` (`6.1-dev-trial-12.log`) |
| Sprawdzenie pozostałości po próbie | `9cef0934` | 0 kluczy `InnoTrial`, 0 folderów `mediastation-inno-*` |
| `dotnet test --filter "Category!=Desktop"` | `9cef0934` | kod 0, 8004 passed, 0 failed, 0 skipped (`6.1-dev-test-1.log`) |
| `powershell ... tools/run-gates.ps1 -SelfTest` i `pwsh ... -SelfTest` | `9cef0934` | kod 0, `SELFTEST PASS` (55 przypadków) w obu |
| `git diff --stat ba01ba17..HEAD` | `0819ecf8` | tylko `tools/installer/`, `InnoPinScriptTests.cs`, bilet 6.1 i ten plan |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.1` | `0819ecf8` | kod 0, `GATE PASS`; `DOTNET passed=8004 failed=0 skipped=0`, `MAP gap=0` (`6.1-dev-gate-1.log`); około 7009 s razem z czekaniem na mutex (21:37:06 do 23:33:55) |

Logi leżą w `%TEMP%\mediastation-briefs`. Linie `PASS` próby (identyczne w obu powłokach): `compiler`, `stub`; dla kodów 0, 20, 21, 22, 23: `install-exit-<k>`, `uninstall-string-silent-<k>`, `uninstall-exit-<k>`, `key-removed-<k>`; `form-empty-0`, `form-empty-20`, `form-empty-21`, `form-empty-22`, `form-ticked-23`; `abort-exit-code`, `abort-keeps-install`, `abort-second-uninstall`; `clean`, `machine` (1115 wpisów, 0 dodanych, 0 usuniętych).

**Ryzyka, które zostają:**

- Odmowy `get-inno.ps1` bez testu (wyżej).
- Gałęzie `FAIL` w `trial-inno.ps1` dla pozostałości (`clean`, `machine`) nie były wywołane; kontrola jednorazowa wywołała tylko błędy kodu, cyklu i formularza.
- Próba jest tylko cicha: wygląd okna, klawiatura, `ShowModal` i brak drugiego pytania z `/SILENT` nie zostały zaobserwowane. Sprawdza je krok `uninstall-window` próby 6.5 i odbiór epiki na UM760.

Live: `not-applicable`, powód `live checks off`.

Workflow `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

2026-12-27, ran on ALDER (płyta `B760 Pro RS/D4`). Skill `bmad-review`, soczewki `adversarial` (18 znalezisk), `edge-case-hunter` (19) i `verification-gap` (4). Zakres: `ba01ba17..2cac70e0` bez tego planu; plan dostała tylko soczewka `edge-case-hunter`. Soczewki redakcyjne pominięte, bo treść to kod.

**Wynik:** 41 znalezisk: 38 patch, 0 defer, 3 reject. Poprawki: `cca87cb3`. `deferred-work.md` bez zmian, bo nic nie jest odłożone. W nawiasie stoi soczewka: A, E albo V.

**Patch:**

- Sprzątanie próby przerywał błąd WMI, więc klucz `HKCU` i foldery zostawały (A, 2×E, V). Każdy krok biegnie teraz osobno, a błąd jednej próby nie zatrzymuje sprzątania następnych. Dowód: test `The_cleanup_of_the_trial_…`, który na starym skrypcie jest czerwony.
- Sprzątanie próby nie miało testu (V). Ten sam test uruchamia prawdziwe funkcje z żywym procesem, kluczem i folderem. Klucz z innym id zostaje.
- Sprzątanie szukało procesów tylko raz (A). Teraz powtarza to, aż nie ma żadnego.
- Błąd `schtasks` albo WMI poza `try` kończył próbę bez linii `TRIAL FAIL` (A, 2×E). Te kroki dają teraz `FAIL` i werdykt.
- Kod wyjścia `schtasks` nie był sprawdzany (E). Kod inny niż 0 daje teraz `FAIL`.
- Limit 120 s dla `get-inno.ps1` był krótszy niż jego własne limity, a po limicie ginął tylko jeden proces (A, E). Limit ma teraz 300 s, a po każdym limicie ginie całe drzewo. To zmienia limit 120 s z planu tylko dla `get-inno.ps1`.
- Próba brała ścieżkę `ISCC.exe` ze stdout, zależnie od kodowania konsoli (E). Teraz używa znanej ścieżki.
- Instalator próbny bez `/trialroot` celował w `\app` w korzeniu dysku (A, E). `InitializeSetup` teraz odmawia, a `UninstallString` ma `/trialroot`.
- `RunStub` brał błąd Windows z `Exec` za kod trybu; błąd 23 przepuściłby odinstalowanie (A, E). Wynik to teraz -1, a przepis dla biletu 6.4 (punkt 6) nazywa tę pułapkę.
- `Exec` z wynikiem `False` nie jest sprawdzony w próbie (A). Notes biletu mówią to i dają te dwa przypadki biletowi 6.4. Cyklu nie dodano, bo Windows może pokazać okno przy zepsutym exe.
- Drugie odinstalowanie nie sprawdzało, czy zaślepka biegła (A). Teraz wymaga `uninstall ok=1 code=0`.
- `stub.log` nie był czytany (A). Nowe sprawdzenie `arguments-<k>` porównuje argumenty z obu faz.
- Pobieranie w PowerShell 7.4+ mogło stać bez limitu (A, E). Dochodzi `OperationTimeoutSeconds`.
- Nieudane rozpakowanie zostawiało pliki w istniejącym pustym folderze, a ten przypadek nie miał testu (A, E, V). Skrypt opróżnia folder i go zostawia; test w obu powłokach.
- Folder pobrania był usuwany jeden raz i bez komunikatu (A, 2×E). Skrypt ponawia przez 10 s, a potem pisze ostrzeżenie na stderr.
- Ctrl+C zostawiał proces rozpakowania (E). `finally` kończy teraz drzewo.
- `url` bez nazwy pliku dawał mylący błąd (A, E). Skrypt odmawia z powodem.
- Odmowy `get-inno.ps1` nie miały testu (A, E). Nowa teoria: 8 odmów w obu powłokach.
- Domyślny plik `inno.json` nie miał testu (V). Test uruchamia kopię skryptu bez `-PinFile`.
- Test limitu czasu mógł być niestabilny pod obciążeniem (A, 2×E). Limit ma 8 s, a test czeka do 10 s na koniec procesu.
- Notes nie mówiły, skąd jest suma (A). Suma jest równa polu `digest` z API GitHub dla wydania `is-7_1_1` (sprawdzone w tym przeglądzie).

**Reject:**

- Próba nie usuwa pozostałości po zabitym wcześniejszym biegu (A). Mogłaby usunąć pliki próby, która biegnie obok. Wpis ma czytelną nazwę, a po poprawce ma też `/trialroot`, więc da się go odinstalować z „Aplikacji”.
- Sprawdzenie `machine` nie porównuje wartości wpisu prawdziwej MediaStation (A). Kod próby zapisuje tylko klucz ze swoim AppId i folder z `/trialroot`; nie ma żadnej ścieżki do wpisu, zadania ani danych MediaStation. Plan każe pokazać obce zmiany jako `INFO`.
- Folder `inno-pin-package-*` zostaje, gdy `csc.exe` nie zbuduje paczki testu (E). Wtedy cała klasa jest czerwona, a zostaje jeden mały plik w `%TEMP%`.
- Część znaleziska o `url` (A): skrypt nie porównuje `version` z `url`. Test pliku przypięcia sprawdza już obie wartości, więc częściowa zmiana wersji jest czerwona w bramce.

**Weryfikacja** (kod z `cca87cb3`; logi w `%TEMP%\mediastation-briefs`):

| Polecenie | Wynik |
| --- | --- |
| `dotnet test --filter "FullyQualifiedName~InnoPinScriptTests&Category!=Desktop"` | 41 passed, 0 failed; kod 8, bo `App.Tests` nie ma pasującego testu (`6.1-review-test-filtered-1.log`) |
| Te same testy na skryptach z `2cac70e0` | 6 failed, 35 passed: nowe testy widzą stare błędy (`6.1-review-test-oldscripts.log`) |
| `trial-inno.ps1` w PowerShell 7.7.1 i 5.1 | kod 0, `TRIAL PASS (37 checks)` w obu; maszyna: 0 dodanych, 0 usuniętych (`6.1-review-trial-1.log`, `-2.log`) |
| Próba z wstawionymi błędami: zaślepka wisi, instalator bez `/trialroot` | `TRIAL FAIL`, kod 1, `PASS clean`, `PASS machine`; nic w korzeniu dysku (`6.1-review-trial-mutation.log`) |
| Pozostałości po wszystkich biegach | 0 kluczy `InnoTrial` i `InnoPinTest`, 0 folderów próby |
| `tools/run-gates.ps1 -SelfTest` w 5.1 i 7 | kod 0, `SELFTEST PASS (55 cases)` w obu (`6.1-review-selftest-51.log`, `-7.log`) |
| `tools/run-gates.ps1 -Ref 6.1-review` | na `bbe2d015` (kod z `cca87cb3`): kod 0, `GATE PASS`; `DOTNET passed=8028 failed=0 skipped=0 desktopExcluded=110`, `MAP gap=0`; 6447 s razem z czekaniem na mutex, z tego ok. 2450 s kroków (`6.1-review-gate-1.log`) |

Live: `not-applicable`, powód `live checks off`.
