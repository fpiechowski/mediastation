---
title: 'Zegar Shella zmienia format 12/24 h po zmianie w Windows bez restartu'
type: bugfix
ticket: '9'
created: '2026-12-25'
status: built
baseline_revision: 'a896b75182b31c5fe01b02c68942a814b175f578'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - src/MediaStation.App/Platform/System/WindowsClockFormat.cs
  - src/MediaStation.App/Platform/System/SystemEventsRegionSource.cs
  - tests/MediaStation.App.Tests/WindowsClockFormatTests.cs
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E01-REQ-13, OKR-1, INV-1, INV-8

**Problem:** Użytkownik zmienia format godziny w Windows, a zegar Shella zostaje w starym formacie do restartu MediaStation. Powód: `WindowsClockFormat` czyta wzór czasu z kultury wątku, a WPF trzyma w operacji Dispatchera ten sam obiekt kultury.

**Approach:** `WindowsClockFormat` czyta krótki wzór czasu prosto z Windows, bez kultury wątku. Start i sygnał zmiany używają tego samego odczytu.

## Boundaries & Constraints

**Always:**
- INV-1: nowy format działa od razu, bez restartu MediaStation.
- INV-8: reszta zachowania MVP zostaje bez zmian.
- BUG-04: `Current()` (start) i `Reread()` (sygnał) dają ten sam wynik przy tym samym stanie Windows.
- BUG-05: język MediaStation nie wpływa na format.
- Reguła `WindowsClockFormat.Of` i jej obecne testy zostają bez zmian.
- Wartości `h24` i `h12` w `settings.clock` zostają bez zmian.
- Wyjątek z obsługi sygnału nie dociera do wątku UI (AD-4).
- Najpierw powstają testy. Czerwony wynik na starym kodzie trafia do planu, potem powstaje poprawka.

**Never:**
- Zmiana ustawień regionalnych Windows w teście albo w sondzie.
- Widoczne okno w teście, cecha `Desktop` na nowych testach, `Assert.Skip`.
- Ustawianie kultury wątku albo `DefaultThreadCurrentCulture` w kodzie produkcyjnym.
- Zmiana Orchestratora, kontraktu `settings`, Shella, `CompositionRoot.cs` albo `SystemEventsRegionSource.cs`.
- Znaleziska L1 i L2 z review epiki: są odroczone do backlogu.
- Live check, aplikacja, Edge z oknem, Moonlight i konto Netflix.

## I/O & Edge-Case Matrix

„Przeciwny wzór” to `h:mm tt`, gdy Windows ma 24 h, i `HH:mm`, gdy Windows ma 12 h.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-02, BUG-03, E01-REQ-13 | Sygnał, jawna kultura wątku | Wątek ma kopię kultury z przeciwnym wzorem; `Reread()` | Format Windows, nie format kultury wątku | Stary kod: czerwona asercja, nie wyjątek |
| BUG-01, BUG-02, INV-1 | Sygnał w operacji Dispatchera | Wątek STA, ta sama kopia kultury, `Reread()` w operacji z kolejki Dispatchera | Format Windows | Stary kod: czerwona asercja |
| BUG-04 | Start | Wątek ma tę samą kopię kultury; `Current()` i `Reread()` | Oba dają format Windows | Stary kod: czerwona asercja |
| BUG-05 | Wzór czasu | `H`, `h`, litery cytowane, pusty wzór | Wyniki obecnych testów `Of` | Pusty wzór: 24 h |
| E01-REQ-13 | Windows nie da wzoru | `GetLocaleInfoEx` zwraca 0 | 24 h, jak dla pustego wzoru | Bez wyjątku, bo wyjątek na starcie zatrzymałby aplikację |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/System/WindowsClockFormat.cs` -- `Of` (bez zmian); `Current()` i `Reread()` czytają dziś `CultureInfo.CurrentCulture`. Tu jest cała poprawka.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- lista CsWin32 dla App.
- `tests/MediaStation.App.Tests/NativeMethods.txt` -- osobna lista dla testów. Projekt testów linkuje `WindowsClockFormat.cs` i generuje własny `PInvoke`, więc potrzebuje tych samych symboli.
- `src/MediaStation.App/Platform/System/Win32ProcessIdentity.cs` -- wzór wywołania `PInvoke` z buforem w tym folderze.
- `tests/MediaStation.App.Tests/WindowsClockFormatTests.cs` -- testy `Of` zostają. `Reread_drops_the_culture_that_the_process_keeps` sprawdza stary mechanizm i odchodzi.
- `tests/MediaStation.App.Tests/StaThread.cs` -- `StaThread.Run`: nowy wątek STA, wyjątek wraca do testu. Użyj go we wszystkich nowych testach.
- Tylko do odczytu: `SystemEventsRegionSource.cs` (domyślny odczyt to `WindowsClockFormat.Reread`, wyjątek daje `regionChangeHandlerFailed`); `CompositionRoot.cs:380` i `:525`; `Orchestrator.Autostart.cs` (`OnClockFormatChanged` pomija ten sam format).
- Tylko do odczytu: `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` szuka w źródle tekstu `WindowsClockFormat.Current()`, więc nazwa `Current` musi zostać.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.App.Tests/WindowsClockFormatTests.cs` -- dodaj trzy testy z matrycy (nazwy w Design Notes) i usuń `Reread_drops_the_culture_that_the_process_keeps` -- BUG-02, BUG-03, BUG-04.
- [x] ten plan, `## Implementation Notes` -- uruchom nowe testy na starym kodzie produkcyjnym; zapisz nazwę każdego czerwonego testu, komunikat asercji i ścieżkę logu -- BUG-03.
- [x] `src/MediaStation.App/Platform/System/NativeMethods.txt`, `tests/MediaStation.App.Tests/NativeMethods.txt` -- dodaj `GetLocaleInfoEx` i `LOCALE_SSHORTTIME` do obu list -- CsWin32.
- [x] `src/MediaStation.App/Platform/System/WindowsClockFormat.cs` -- czytaj wzór przez `GetLocaleInfoEx`; usuń `ClearCachedData` i odczyt kultury; popraw komentarze klasy i metod -- BUG-01, BUG-02, BUG-04.

**Acceptance Criteria:**
- BUG-01, E01-REQ-13, INV-1, OKR-1: WHEN format godziny w Windows się zmieni, MediaStation shall pokazać zegar Shella w nowym formacie bez restartu.
- BUG-03: WHEN nowe testy biegną na kodzie z `ed0976e6`, każdy z trzech testów shall dać czerwoną asercję z oczekiwanym i faktycznym formatem.
- BUG-05, INV-8: WHEN biegną testy .NET z filtrem `Category!=Desktop`, wszystkie obecne testy `Of`, źródła regionu i Orchestratora shall przejść bez zmian w ich kodzie.

## Implementation Notes

Etap dev, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-25.

**Czerwony wynik na starym kodzie (BUG-03).** Nowe testy i stary kod produkcyjny (`a896b751`, kod aplikacji jak w `ed0976e6`). Kod 2, 13 testów, 3 czerwone, 10 zielonych. Log: `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.9-dev-test-1.log`.

| Czerwony test | Komunikat asercji |
| --- | --- |
| `Reread_gives_the_format_of_Windows_when_the_thread_has_a_culture_of_its_own` | `Assert.Equal() Failure: Values differ`, `Expected: H24`, `Actual: H12` |
| `Current_and_Reread_give_the_same_format_when_the_thread_has_a_culture_of_its_own` | `Assert.Equal() Failure: Values differ`, `Expected: Tuple (H24, H24)`, `Actual: Tuple (H12, H12)` |
| `Reread_gives_the_format_of_Windows_in_a_dispatcher_operation` | `Assert.Equal() Failure: Values differ`, `Expected: H24`, `Actual: H12` |

**Zmienione pliki:** `WindowsClockFormat.cs`, `WindowsClockFormatTests.cs` i oba `NativeMethods.txt`.

**Decyzja (2026-12-25 (auto)):** test Dispatchera sprawdza w operacji, że operacja ma kulturę z przeciwnym wzorem. Bez tego test mógłby przejść bez tej kultury.

**Decyzja (2026-12-25 (auto)):** audyt matrycy pokazał, że żaden test nie dochodził do wiersza „Windows nie da wzoru”. Odczyt ma teraz wewnętrzną metodę `Read(string? localeName)`, a `Current()` woła `Read(null)`. Czwarty test, `The_read_gives_24_hours_when_Windows_gives_no_pattern`, podaje nazwę locale, której Windows nie zna. Ten test nie kompiluje się na starym kodzie, więc wynik z BUG-03 powstał przed nim.

**Powtórzenie czerwonego wyniku:** plik testów z commita `d9ad9717` na kodzie aplikacji z `a896b751`.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 16 findings — high 0, medium 1, low 10, false 5, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: żaden test nie zmienia wzoru między dwoma odczytami, więc pamięć podręczna w `Current()` przeszłaby testy — kod nie ma pamięci podręcznej; test wymaga nowego szwu albo zmiany ustawień Windows, której intencja zabrania.
  - `[low]` `[reject]` Blind 2: żaden test nie sprawdza, że odczyt bierze zmianę użytkownika — odczyt nie podaje `LOCALE_NOUSEROVERRIDE`; dowód wymaga zmiany ustawień Windows, a to jest krok U6 akceptacji.
  - `[low]` `[reject]` Blind 3a: żaden test nie uruchamia `SystemEventsRegionSource` z domyślnym odczytem — tej linii zmiana nie rusza; test wymaga nowego szwu dla `SystemEvents`.
  - `[low]` `[reject]` Blind 3b: test Dispatchera ustawia jawną kulturę i nie odtwarza starego obiektu WPF — stary wzór wymaga zmiany ustawień Windows; nowy odczyt nie czyta żadnej kultury.
  - `[false]` `[reject]` Blind 3c: test `Current_and_Reread_...` nie może paść inaczej niż test `Reread` — test pilnuje BUG-04 i padnie, gdy odczyt startu i odczyt sygnału się rozejdą.
  - `[low]` `[reject]` Blind 4: nieudany odczyt po sygnale po cichu daje 24 h — udokumentowane błędy `GetLocaleInfoEx` to zły argument albo za mały bufor, a argumenty są stałe i bufor ma maksimum 80 znaków; matryca każe dać 24 h bez wyjątku; log wymaga nowej gałęzi.
  - `[low]` `[reject]` Blind 5: plan zapisuje tylko czerwony przebieg — uwaga o pliku planu bez wady w kodzie; wyniki zielone zapisuje `## Verification` przy Finalize.
  - `[low]` `[reject]` Blind 6: plan nie pasuje do kodu (czwarty test, `Read`) i czerwony przebieg trudno powtórzyć — uwaga o pliku planu; decyzja jest w `## Implementation Notes`, dopisano tam commit pliku testów.
  - `[medium]` `[patch]` Verification gap 1: żaden test nie sprawdza, że odczyt daje `H12` z prawdziwego wzoru Windows; na maszynie z 24 h odczyt, który zawsze daje 24 h, przeszedłby testy — poprawione (commit `03926b82`): test `The_read_gives_12_hours_for_a_locale_with_12_hours` woła `Read` dla `en-US` (dla użytkownika z `en-US`: `en-CA`).
  - `[low]` `[reject]` Intent 1: testy kończą się na wyniku odczytu, a BUG-01 mówi o zegarze Shella — dalsze ogniwa zmiana nie rusza i mają własne testy; cała droga wymaga działającej aplikacji (live, U6).
  - `[low]` `[reject]` Intent 2: testy nie zmieniają Windows, więc nie pokazują nowej wartości po prawdziwej zmianie — intencja zabrania zmiany ustawień i daje ten dowód akceptacji epiki (U6).
  - `[low]` `[reject]` Intent 3: test Dispatchera nie pokazuje, że WPF sam tworzy i trzyma obiekt kultury — ten dowód daje sonda z Design Notes; nowy odczyt nie czyta kultury.
  - `[false]` `[reject]` Intent 4: BUG-04 ma dowód tylko na poziomie funkcji, a równość wynika z budowy — BUG-04 wymaga tego samego formatu na starcie i po sygnale, a to jest ten sam odczyt.
  - `[false]` `[reject]` Intent 5: oczekiwana wartość testu używa produkcyjnego `Of` — `Of` się nie zmienia i ma testy z literałami.
  - `[false]` `[reject]` Intent 6: dodatki poza intencją (`Read`, czwarty test, brak logu) — `Read` jest `internal`, test pokrywa wiersz matrycy, a matryca każe dać 24 h bez wyjątku.
  - `[false]` `[reject]` Intent 7: plan nie zapisuje zielonych przebiegów w Implementation Notes — miejscem na te wyniki jest `## Verification`, i tam są przy Finalize.

## Design Notes

Decyzje niżej: 2026-12-25 (auto), etap planu.

**Dowód przyczyny na .NET aplikacji.** Sonda na ALDER, .NET 10.0.13, WPF, poza repo, bez okna i bez zmiany ustawień Windows (`HH:mm`):

| Wątek | Obiekt kultury po `ClearCachedData()` | Wzór z kultury | `GetLocaleInfoEx` |
| --- | --- | --- | --- |
| zwykły | nowy | nie zapisano | `HH:mm` |
| operacja Dispatchera | ten sam | `HH:mm` | `HH:mm` |
| operacja Dispatchera, jawna kopia z `h:mm tt` | ten sam | `h:mm tt` | `HH:mm` |

Granica dowodu: nikt nie zmienił prawdziwego ustawienia Windows. Sprawdzi to krok U6 akceptacji epiki.

**Odczyt.** `null` jako nazwa locale znaczy `LOCALE_NAME_USER_DEFAULT`. Wynik ma wtedy zmiany użytkownika z ustawień regionalnych. Wzór ma najwyżej 80 znaków razem z końcowym zerem, a zwrócona długość liczy to zero. Wywołanie sprawdzone w sondzie z CsWin32 0.3.363:

```csharp
Span<char> pattern = stackalloc char[80];
var length = PInvoke.GetLocaleInfoEx(null, PInvoke.LOCALE_SSHORTTIME, pattern);
return length > 0 ? Of(new string(pattern[..(length - 1)])) : Of("");
```

**Dwie nazwy zostają.** `Reread()` to ten sam odczyt co `Current()`, więc woła `Current()`. Verification ticketu wymienia `Reread()`, a test w `Core.Tests` szuka `Current()`. Dzięki temu źródło regionu i `CompositionRoot` się nie zmieniają.

**Testy.**
- `Reread_gives_the_format_of_Windows_when_the_thread_has_a_culture_of_its_own`
- `Reread_gives_the_format_of_Windows_in_a_dispatcher_operation`
- `Current_and_Reread_give_the_same_format_when_the_thread_has_a_culture_of_its_own`

- Oczekiwany format czytaj bez kodu odczytu z produkcji: nowy wątek, `CultureInfo.CurrentCulture.ClearCachedData()`, potem `ShortTimePattern` i `Of`. Start wątku to `UnsafeStart()`, bo .NET przenosi jawną kulturę do nowego wątku przez `ExecutionContext`.
- Kopia kultury: `(CultureInfo)CultureInfo.CurrentCulture.Clone()` z przeciwnym wzorem. Ustaw ją w ciele `StaThread.Run`, wtedy nie wychodzi do innych testów.
- Każdy test sprawdza najpierw, że wzór kultury wątku daje inny format niż Windows. Bez tego test mógłby przejść na starym kodzie.
- Test Dispatchera: `BeginInvoke` z odczytem, potem `BeginInvokeShutdown`, potem `Dispatcher.Run()`. Nie używaj `Invoke` na tym samym wątku, bo może pominąć kolejkę. Asercja po `Run` sprawdza też, że operacja się wykonała.
- Dispatcher tworzy tylko niewidoczne okno komunikatów. Strażnik `DesktopTraitGuardTests` go nie wymienia, więc wyjątek nie jest potrzebny.

**Architektura.** AD-26 „Język” już mówi, że zmiana działa bez restartu. Ticket przywraca tę regułę, więc dokument się nie zmienia.

**Ryzyko edycji.** Pliki mają CRLF w katalogu roboczym. Po każdej zmianie sprawdź `git diff --stat`.

## Auto Run Result

Status: built

Etap dev, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-25.

**Zmiana.** `WindowsClockFormat` czyta krótki wzór czasu z Windows przez `GetLocaleInfoEx`, a nie z kultury wątku. `Current()` i `Reread()` robią ten sam odczyt.

**Pliki:**
- `src/MediaStation.App/Platform/System/WindowsClockFormat.cs` -- nowy odczyt i wewnętrzne `Read(string? localeName)`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- `GetLocaleInfoEx`, `LOCALE_SSHORTTIME`.
- `tests/MediaStation.App.Tests/NativeMethods.txt` -- te same dwa symbole.
- `tests/MediaStation.App.Tests/WindowsClockFormatTests.cs` -- pięć nowych testów, bez starego testu `ClearCachedData`.

**Review (thorough, cztery soczewki):** 16 uwag. Poprawki: 1 (medium: brak testu, że odczyt daje 12 h). Odroczone: 0. Odrzucone: 15, każda z powodem w `## Review Triage Log`.

**Dalszy review:** `followup_review_recommended: false`. Poprawki według oceny: medium 1.

**Weryfikacja:** testy ticketu 15/15, testy .NET bez `Desktop` 6874/6874, `dotnet build` bez błędów, `tools/run-gates.ps1 -Ref 1.9` kończy się `GATE PASS`. Zapis komend jest w `## Verification`.

**Ryzyka, które zostają:**
- Nikt nie zmienił prawdziwego ustawienia Windows przy działającym MediaStation. Sprawdzi to krok U6 akceptacji epiki.
- Gdy `GetLocaleInfoEx` nie da wzoru, zegar przechodzi na 24 h bez linii w logu. Matryca przyjmuje ten wynik.
- `bmad-build-auto` jest przestarzały. Zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `ed0976e6`. Etap planu nie uruchomił testów ani budowy repo, tylko sondę z Design Notes.

**Commands:**
- `git merge-base --is-ancestor ed0976e6 HEAD` -- expected: kod 0.
- `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~WindowsClockFormatTests&Category!=Desktop"` na starym kodzie produkcyjnym -- expected: kod różny od 0, czerwone są dokładnie trzy nowe testy, każdy z asercją.
- ta sama komenda po poprawce -- expected: kod 0.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0. Całe wyjście zapisz do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.9-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- `git diff --stat ed0976e6 -- src tests` -- expected: tylko cztery pliki z listy zadań.
- `tools/run-gates.ps1 -Ref 1.9` -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min.

Komendy z testami trzymają mutex bramki `Local\MediaStation.Gate` od początku do końca. `tools/run-gates.ps1` bierze go sam, więc nie uruchamiaj jej w środku tego bloku.

**Zapis uruchomień etapu dev (ALDER, 2026-12-25).** Logi leżą w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`.

| Komenda | Commit | Kod | Wynik | Log |
| --- | --- | --- | --- | --- |
| `git merge-base --is-ancestor ed0976e6 HEAD` | `a896b751` i `03926b82` | 0 | na bazie | — |
| `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~WindowsClockFormatTests&Category!=Desktop"` (stary kod) | `a896b751` + nowy plik testów | 2 | 13 testów, 3 czerwone (nazwy w Implementation Notes) | `1.9-dev-test-1.log` |
| ta sama (po poprawce) | `a896b751` + poprawka (potem `d9ad9717`) | 0 | 13/13 | `1.9-dev-test-2.log` |
| `dotnet build MediaStation.slnx --no-incremental` | to samo | 0 | 0 błędów, żadnego ostrzeżenia w zmienionych plikach | `1.9-dev-build-1.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | `d9ad9717` | 0 | 6872/6872 | `1.9-dev-test-3.log` |
| komenda testów ticketu | `d9ad9717` + szew `Read` (potem `48af7b22`) | 0 | 14/14 | `1.9-dev-test-4.log` |
| `dotnet build MediaStation.slnx --no-incremental` | to samo | 0 | 0 błędów | `1.9-dev-build-2.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | to samo | 0 | 6873/6873 | `1.9-dev-test-5.log` |
| komenda testów ticketu | `95c3f8c7` + test 12 h (potem `03926b82`) | 0 | 15/15 | `1.9-dev-test-6.log` |
| `dotnet build MediaStation.slnx --no-incremental` | to samo | 0 | 0 błędów | `1.9-dev-build-3.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | to samo | 0 | 6874/6874 | `1.9-dev-test-7.log` |
| `git diff --stat ed0976e6 -- src tests` | `03926b82` | 0 | tylko cztery pliki z listy zadań | — |

Żaden przebieg po poprawce nie ma czerwonego testu.

**Bramka.** `tools/run-gates.ps1 -Ref 1.9`, commit `bde059f3`, kod 0, ostatnia linia `GATE PASS`. 24 kroki, suma 2137.7 s, czas od startu do końca około 36 min (03:27:44 do 04:03:25). Log: `1.9-dev-gate-1.log`.

| Krok | Wynik | Sekundy |
| --- | --- | --- |
| `dotnet-test` | PASS | 140.9 |
| `dotnet-list-desktop` | PASS | 1.5 |
| `npm-ci`, `npm-contracts`, `npm-build-shell`, `npm-typecheck` | PASS | 2.8, 3.7, 3.9, 3.3 |
| `npm-test`, `npm-test-edge` | PASS | 17.7, 184.2 |
| `selftests` | PASS | 1151.5 |
| `check-checks-module` [5.1], [7] | PASS | 161.0, 116.8 |
| `check-run-entries` [5.1], [7] | PASS | 26.4, 23.5 |
| `check-dpad-verdict` [5.1], [7] | PASS | 18.0, 15.6 |
| `check-watch-keys-prompt` [5.1], [7] | PASS | 114.6, 111.6 |
| `check-dpad-title-steps` [5.1], [7] | PASS | 6.0, 5.7 |
| `check-dpad-login-step` [5.1], [7] | PASS | 6.9, 6.9 |
| `check-log-append` [5.1], [7] | PASS | 5.5, 3.3 |
| `coverage-map` | PASS | 6.4 |

Liczniki bramki: `DOTNET passed=6874 failed=0 skipped=0 desktopExcluded=110`, `MAP covered=33 live-only=263 gap=0`, `DOTNET-SDK version=10.0.402`.

**Live (not-applicable: live checks off):**
- MediaStation działa przy formacie 24 h. Zmień w Windows format godziny na 12 h: zegar Shella pokazuje `AM` albo `PM` bez restartu, a log nie ma `regionChangeHandlerFailed`. Zmień z powrotem na 24 h: zegar wraca do 24 h -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760 (krok U6).
