---
title: 'Strażnik L0 widzi API Win32 z DW-411'
type: feature
ticket: '16'
created: '2026-12-03'
status: built
baseline_revision: 'd14b1234b729328a37ec48ea17a4c724a7e5e0ec'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Od ticketu 2.9 (`94dfe47`) bramkę woła także `release.yml`, więc testy `MediaStation.App.Tests` bez cechy `Desktop`, które tworzą obiekty Win32, biegną w `ci.yml` i przy wydaniu. Strażnik L0 (`DesktopTraitGuardTests.cs:20-31`) nie zna `SystemEvents`, `RegisterPowerSettingNotification` ani okna message-only. Wpis DW-411 nadal mówi, że `release.yml` uruchamia tylko testy Core.

**Approach:** Zamknięta lista API strażnika dostaje trzy nowe pozycje. Klasa, która ich używa, ma cechę `Desktop` albo wpis na jawnej liście wyjątków strażnika z powodem `(auto)`. Wybrany wariant: lista wyjątków dla czterech klas, bo żadna nie potrzebuje sesji interaktywnej (dowód w Design Notes). `desktopExcluded` zostaje 110. DW-411 dostaje aktualny powód i status `done`; DW-407 dostaje uwagę.

## Boundaries & Constraints

**Always:**
- Zmieniasz tylko `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs`, wpisy DW-411 i DW-407 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` oraz ten plan.
- Wyjątek zwalnia klasę tylko z trzech nowych API. API z listy ticketu 2.2 (`SendInput`, `keybd_event`, `SetForegroundWindow`, `SetWindowsHookEx*`, `ShowWindow`, `ShowWindowAsync`, `.Show()`, `.ShowDialog(`, `notepad`) zawsze wymagają cechy. Wyjątek nie zmienia sprawdzenia `Assert.Skip*`.
- Wyjątek ma klucz: ścieżka pliku względem `tests/MediaStation.App.Tests` i nazwa klasy najwyższego poziomu. Każdy powód zawiera datę i `(auto)`.
- `deferred-work.md` zostaje z końcami linii LF (ticket 2.17, `.gitattributes`). Kod, komentarze i komunikaty po angielsku; wpisy DW i plan po polsku.
- Testy .NET tylko z `--filter "Category!=Desktop"`. Każdy pełny bieg zapisz w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-<k>.log`; ścieżkę i nazwę każdego czerwonego testu wpisz do `## Implementation Notes`.

**Never:**
- Nie edytuj `tools/run-gates.ps1`, `.github/workflows/*`, plików ticketów 2.14 i 2.15, `src/`, czterech klas w `tests/MediaStation.App.Tests/` ani innych wpisów DW.
- Nie dodawaj cechy `Desktop` do żadnej klasy (wybrany wariant to lista wyjątków).
- Nie powtarzaj bramki po czerwieni, żeby ukryć flaky test; czerwony test spoza zakresu dostaje wpis DW (pierwszy wolny numer).
- Nie uruchamiaj aplikacji, Edge z oknem, `tools/check-*` jako żywego checku ani niczego na koncie Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nowe API bez cechy | klasa testowa z `SystemEvents.X += h;`, `PInvoke.RegisterPowerSettingNotification(...)`, `CreateWindowEx(...)`, `CreateWindowExW(...)`, `HWND_MESSAGE`, `new HwndSource(p)` albo `new MessageOnlyWindow()`, bez cechy i bez wyjątku | jedno naruszenie z plikiem, `class FooTests ` i etykietą API | test strażnika czerwony |
| Ta sama klasa z cechą | jak wyżej plus `[Trait("Category", "Desktop")]` | brak naruszenia | — |
| Ta sama klasa z wyjątkiem | jak w wierszu 1, wyjątek `(FooTests.cs, FooTests)` | brak naruszenia | — |
| Wyjątek nie zwalnia starego API | klasa z wyjątkiem woła `SendInput` | jedno naruszenie, etykieta tylko `SendInput` | test czerwony |
| Wyjątek innej klasy albo pliku | wyjątek `(FooTests.cs, OtherTests)` albo `(Other.cs, FooTests)` | naruszenie zostaje | test czerwony |
| Nazwa podobna do API | `SystemEventsDisplayChangeSource`, `HwndSourceHook`, `HwndMessage`; `SystemEvents` tylko w komentarzu albo w tekście literału | brak naruszenia | — |
| Repo z listą wyjątków | 4 wpisy (Code Map) | test na prawdziwych plikach zielony | — |
| Wpis listy niepoprawny | plik nie istnieje, klasa nie jest klasą testową, klasa ma cechę albo powód bez `(auto)` | test poprawności listy czerwony z nazwą wpisu | test czerwony |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- jedyny plik kodu. `DesktopApis` (linie 20-31): dodać trzy pozycje z flagą „może mieć wyjątek”; stare pozycje bez flagi. `Analyze` (486-528): dziś `apis` liczy się na plik, a naruszenie dostaje każda klasa testowa bez cechy (507-511); po zmianie klasa z wyjątkiem dostaje naruszenie tylko dla API bez flagi. `Check` (480-484) i `AnalyzeAppTests` (896-905): przekazać listę wyjątków (w pamięci pustą albo własną testu, na repo prawdziwą). Reużyj `Lex`, `FindTypes`, `HeaderBefore`, `TestClass`, `TraitHint`; lekser bez zmian.
- `tests/MediaStation.App.Tests/PowerNotificationsHarnessTests.cs:20` -- dziś: `SystemEvents` w kodzie (305-307, 344-345), `MessageOnlyWindow` w kodzie (90 i dalej), `RegisterPowerSettingNotification` tylko w komentarzach. Wynik strażnika po zmianie: złapana (`SystemEvents`, message-only window). Nie edytować.
- `tests/MediaStation.App.Tests/SessionEndSignalSourceTests.cs:15` -- `SystemEvents` w kodzie (141-142, 154-155). Złapana (`SystemEvents`). Nie edytować.
- `tests/MediaStation.App.Tests/SystemEventsDisplayChangeSourceTests.cs:14` -- `SystemEvents` w kodzie (72-73, 79-80). Złapana (`SystemEvents`). Nie edytować.
- `tests/MediaStation.App.Tests/Win32MonitorLookupTests.cs:13` -- tylko `GetSystemMetrics` i `Win32MonitorLookup` (bez API z listy). Niezłapana; dostaje wpis listy, bo wymaga go verify (2). Nie edytować.
- `tests/MediaStation.App.Tests/MessageOnlyWindow.cs:14-29` -- pomocnik bez testów: okno przez `HwndSource` z `ParentWindow = new(-3)`; `HWND_MESSAGE` i `CreateWindowEx` stoją tylko w komentarzu i w `NativeMethods.txt`. Dlatego wzorzec okna message-only obejmuje też `HwndSource` i `MessageOnlyWindow`. Plik bez klasy testowej nie daje naruszenia.
- `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs:19,45,439` -- `HwndSource` i `MessageOnlyWindow.Pump` w klasie z cechą: bez naruszenia. Inne pliki App.Tests: 0 trafień nowych wzorców w kodzie (`StaThread.cs:6` tylko komentarz).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4438-4445` (DW-407) i `:4474-4481` (DW-411) -- wpisy do zmiany.
- `tools/run-gates.ps1:28` -- `desktopExcluded` to liczba `Discovered <n> tests` z listy `Category=Desktop`; bez zmiany cech zostaje 110 (ostatni bieg: plan 2.13, `DOTNET passed=5886 failed=0 skipped=0 desktopExcluded=110`). Nie edytować.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- (a) Do `DesktopApi` dodać flagę `Exemptable`. Nowe pozycje: `SystemEvents` (`\bSystemEvents\b`), `RegisterPowerSettingNotification` (`\bRegisterPowerSettingNotification\b`), `message-only window` (`\b(?:CreateWindowEx\w*|HWND_MESSAGE|HwndSource|MessageOnlyWindow)\b`); wszystkie w widoku kodu (bez komentarzy i tekstu literałów), z rozróżnieniem wielkości liter. (b) Dodać rekord wyjątku (plik, klasa, powód) i statyczną listę `DesktopTraitExceptions` z czterema wpisami z Design Notes. (c) `Analyze` przyjmuje listę wyjątków; klasa testowa bez cechy z wyjątkiem dostaje naruszenie tylko dla API bez `Exemptable`; komunikat wymienia tylko API bez zwolnienia i mówi, że wyjście to cecha albo wpis w `DesktopTraitExceptions` (dla API z flagą). (d) Nowy test na repo: każdy wpis listy wskazuje istniejący plik, klasę testową najwyższego poziomu w tym pliku, klasę bez cechy `Desktop`, a powód zawiera `(auto)`. (e) Testy w pamięci dla każdego wiersza matrycy I/O, w tym `[Theory]` z siedmioma fragmentami wiersza 1 (czerwone bez cechy, zielone z cechą, zielone z wyjątkiem). (f) Zaktualizować `<summary>` klasy i listy (AD-20, DW-411, ticket 2.16). -- zakres ticketu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-411: tytuł i `reason` z aktualnym powodem (od 2.9, `94dfe47`, `release.yml` woła `tools/run-gates.ps1 -Ref release`, więc te klasy biegną też przy wydaniu; komentarz `release.yml` o testach `Desktop` zostaje prawdziwy). `status: done 2026-12-03` i linia `Update 2026-12-03 (auto), Dev 2.16 (epic-bramka-i-ci), ran on <maszyna>:` z wariantem, wynikiem strażnika co do klasy, `desktopExcluded=110` i tym, że wynik na runnerze sprawdza U1 (czerwień tam: nowy wpis DW i cecha `Desktop` dla tej klasy). DW-407: tylko nowa linia `Update 2026-12-03 (auto), Dev 2.16`: lista dostała trzy API Win32 z listą wyjątków, pomocnik `MessageOnlyWindow` z punktu (1) jest teraz znany po nazwie; reszta punktów otwarta, `status: open`. -- verify (4).

**Acceptance Criteria:**
- Given gałąź po zmianie, when `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.DesktopTraitGuardTests"`, then kod 0, a log ma testy w pamięci dla każdego nowego API (czerwień bez cechy, zieleń z cechą i z wyjątkiem) i test poprawności listy.
- Given wpis `PowerNotificationsHarnessTests` tymczasowo usunięty z listy (próba mutacji, bez commitu), when ta sama komenda, then kod różny od 0 i komunikat `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` z `PowerNotificationsHarnessTests.cs: class PowerNotificationsHarnessTests uses SystemEvents/message-only window`; po przywróceniu wpisu kod 0. Wynik w Implementation Notes.
- Given gałąź po zmianie, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.16` (jeden bieg; jego krok `dotnet-test` to jedyny pełny bieg `dotnet test --filter "Category!=Desktop"`), then `GATE PASS` i linia `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110`, przepisana do planu.
- Given gałąź po zmianie, when `git diff --stat d14b1234b729328a37ec48ea17a4c724a7e5e0ec`, then tylko `DesktopTraitGuardTests.cs`, `deferred-work.md` i ten plan.
- Given `deferred-work.md` po zmianie, when czytasz DW-411, then tytuł i `reason` nie mówią już, że `release.yml` uruchamia tylko testy Core, a wpis ma `status: done 2026-12-03` i linię `Update 2026-12-03 (auto)`; DW-407 ma linię `Update 2026-12-03 (auto)` i `status: open`; `git ls-files --eol` daje dla pliku `w/lf`.

## Implementation Notes

Dev 2.16, 2026-12-03, ran on ALDER. Baza `d14b1234b729328a37ec48ea17a4c724a7e5e0ec` (`git merge-base --is-ancestor` kod 0). Wszystkie biegi na commicie bazowym z drzewem roboczym zmienionym przez ten ticket (zmiany niezacommitowane do końca kroku review).

**Zmiany:**
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs`: `DesktopApi` ma flagę `Exemptable`; trzy nowe pozycje `DesktopApis` (`SystemEvents`, `RegisterPowerSettingNotification`, `message-only window` z wzorcem `CreateWindowEx*|HWND_MESSAGE|HwndSource|MessageOnlyWindow`); rekord `DesktopTraitException` i lista `DesktopTraitExceptions` z czterema wpisami z Design Notes (powody po angielsku, każdy z `2026-12-03 (auto)`); `Analyze` i `Check` przyjmują listę wyjątków (domyślnie pusta), klasa z wyjątkiem dostaje naruszenie tylko za API bez `Exemptable`, a komunikat ma „or an entry in DesktopTraitExceptions” tylko, gdy blokuje API z flagą; `AnalyzeAppTests` przekazuje prawdziwą listę; nowa funkcja `ExceptionProblems`; nowe testy: `Each_Win32_API_of_ticket_2_16_is_a_violation_without_the_trait_or_an_exception` (Theory, 7 fragmentów), `An_exception_does_not_free_the_class_from_an_API_of_the_old_list`, `An_exception_of_another_class_or_file_leaves_the_violation` (Theory, 2), `A_similar_name_a_comment_or_a_literal_is_not_a_Win32_API_of_ticket_2_16` (Theory, 6), `The_exception_list_of_the_repo_has_the_four_classes_of_DW_411`, `Every_exception_entry_names_an_existing_test_class_without_the_trait`, `An_exception_entry_with_a_missing_file_a_non_test_class_a_trait_or_no_auto_reason_is_a_problem`; zaktualizowany `<summary>` klasy.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-411 (tytuł, `reason`, `status: done 2026-12-03`, linia `Update`), DW-407 (tylko linia `Update`, `status: open`). `git ls-files --eol`: `i/lf w/lf`.
- Wariant z planu bez zmian: lista wyjątków, nie cecha `Desktop`; `desktopExcluded` zostaje 110.

**Komendy (komenda, kod wyjścia, commit, log):**
1. `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.DesktopTraitGuardTests"` -- kod 0, 64 z 64, 0 czerwonych; commit `d14b1234…` + drzewo robocze; log `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-1.log`.
2. To samo po próbie mutacji (klucz wpisu `PowerNotificationsHarnessTests` zmieniony na `MutatedAwayTests`, bez commitu, plik przywrócony, `cmp` z kopią zgodne) -- kod 2, 3 czerwone: `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` z komunikatem `PowerNotificationsHarnessTests.cs: class PowerNotificationsHarnessTests uses SystemEvents/message-only window but has no [Trait("Category", "Desktop")] or an entry in DesktopTraitExceptions`, `Every_exception_entry_names_an_existing_test_class_without_the_trait` i `The_exception_list_of_the_repo_has_the_four_classes_of_DW_411`; log `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-2-mutation.log`. Po przywróceniu kod 0 (ten sam stan co bieg 1; bramka niżej potwierdza). Wynik strażnika co do klasy zgodny z Design Notes: `PowerNotificationsHarnessTests` (`SystemEvents`, okno message-only), `SessionEndSignalSourceTests` i `SystemEventsDisplayChangeSourceTests` (`SystemEvents`) złapane; `Win32MonitorLookupTests` niezłapana.
3. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.16` -- kod 0, `GATE PASS`, `DOTNET passed=5905 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`; commit `d14b1234…` + drzewo robocze; log `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-3-gates.log`. To jedyny pełny bieg `dotnet test --filter "Category!=Desktop"`; czerwonych testów nie było, więc bez nazw do wpisu.
4. Po review (patch: wzorzec daty w powodzie wpisu): `dotnet test` jak w punkcie 1 -- kod 0, 64 z 64; log `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-4-patch.log`. Potem ponowna bramka (kod się zmienił): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.16` -- kod 0, `GATE PASS`, `DOTNET passed=5905 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`; log `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.16-dev-test-5-gates-after-patch.log` (pierwszy start tej bramki czekał na mutex `Local\MediaStation.Gate` zajęty przez inną sesję i został zatrzymany po limicie czasu tła; bez żadnego wyniku; drugi start przeszedł). Bez czerwonych testów. Bieg z punktu 3 (przed patchem) to pierwszy pełny bieg; powtórka wynikła ze zmiany kodu.
5. `git diff --stat d14b1234…`: `deferred-work.md` 8 linii, `DesktopTraitGuardTests.cs` 196 linii, plus ten plan (nowy plik); żadnych zmian w `tools/`, `.github/`, `src/`. `git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md`: `i/lf w/lf`.

**Live (not-applicable):** wynik czterech klas na runnerze `windows-latest`: `not-applicable`, powód `brak pushu w buildzie` (sprawdza go odbiór U1). Pozostałe punkty żywe: `not-applicable`, powód `live checks off`.

**Audyt matrycy I/O:** wiersz 1: Theory z 7 fragmentami; wiersz 2: ta sama Theory (z cechą); wiersz 3: ta sama Theory (z wyjątkiem); wiersz 4: `An_exception_does_not_free_the_class_from_an_API_of_the_old_list`; wiersz 5: `An_exception_of_another_class_or_file_leaves_the_violation`; wiersz 6: `A_similar_name_a_comment_or_a_literal_is_not_a_Win32_API_of_ticket_2_16`; wiersz 7: `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` z prawdziwą listą (4 wpisy); wiersz 8: `An_exception_entry_with_a_missing_file_a_non_test_class_a_trait_or_no_auto_reason_is_a_problem` i `Every_exception_entry_names_an_existing_test_class_without_the_trait`. Wszystkie biegły i przeszły (bieg 1: 64 z 64, 0 pominiętych).

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 17, false 7, maybe-false 0
- findings:
  - Blind Hunter (11 wierszy, wiersze 3–5 to trzy twierdzenia jednej uwagi):
  - `[low]` `[reject]` Wyjątek zwalnia klasę na stałe ze wszystkich trzech nowych API, powód to wolny tekst — plan tak definiuje wyjątek (Boundaries: zwolnienie z trzech nowych API); wąskie zwolnienie per API dodaje złożoność, której intencja nie żąda.
  - `[low]` `[reject]` Test `The_exception_list_of_the_repo_has_the_four_classes_of_DW_411` duplikuje listę — to przypięcie z macierzy I/O (wiersz „Repo z listą wyjątków: 4 wpisy”); zmiana listy ma wymagać decyzji.
  - `[low]` `[reject]` `ExceptionProblems` nie odrzuca duplikatów wpisów — duplikat jest nieszkodliwy (zwolnienie działa tak samo), a lista ma 4 wpisy.
  - `[low]` `[reject]` Wpis bez trafienia API (martwy) nie jest wykrywany — `Win32MonitorLookupTests` jest takim wpisem celowo (verify (2) ticketu); test poprawności listy z założenia nie wymaga trafienia.
  - `[low]` `[patch]` Sprawdzenie powodu nie wymaga daty, tylko `(auto)` — plan wymaga „datę i `(auto)`”; poprawka: wzorzec `^\d{4}-\d{2}-\d{2} \(auto\)` i dwa dodatkowe przypadki w teście w pamięci. Zastosowana (bez subagenta: nie było subagenta implementacji).
  - `[low]` `[reject]` Komunikat proponuje wpis, gdy obok API z flagą blokuje stare API — komunikat wymienia tylko blokujące API i mówi „cecha albo wpis”; cecha zwalnia ze wszystkiego, więc zdanie jest prawdziwe, szkoda kosmetyczna.
  - `[false]` `[reject]` Dopasowanie ścieżki `e.File == relativePath` kruche na Windows — `AnalyzeAppTests` buduje `Relative` z `Replace('\\', '/')`, więc ścieżki mają zawsze `/`; wszystkie wpisy to pliki najwyższego poziomu.
  - `[false]` `[reject]` DW-411 zamknięty `done` mimo nieznanego wyniku na runnerze — decyzja Sofii i plan: intencja mówi „status, jeśli plan go zamyka”; wpis zapisuje, że runner sprawdza U1, a czerwień tam daje nowy wpis DW.
  - `[low]` `[reject]` Plan wewnętrznie niespójny (status, `Auto Run Result`, pola wyboru) — poprawka to edycja planu (odrzucone z reguły); `Auto Run Result` i status zapisuje Finalize.
  - `[low]` `[reject]` Dowód mutacji to zmiana klucza, nie usunięcie wpisu — notatka mówi, co zrobiono; usunięcie daje ten sam skutek (brak wpisu dla klasy), więc nic poza wyglądem się nie zmienia.
  - `[low]` `[reject]` DW-407 nie zapisuje nowych ograniczeń (nazwa, klucz klasy najwyższego poziomu) — ograniczenia (1) i `partial class` są już na liście punktów DW-407; linia `Update` ma być krótka.
  - Edge Case Hunter (8 wierszy):
  - `[low]` `[patch]` Powód wpisu „foo (auto)” bez daty przechodzi — ta sama przyczyna co wiersz 5 Blind Huntera; naprawione tą samą poprawką.
  - `[low]` `[reject]` Duplikaty wpisów — jak wiersz 3.
  - `[low]` `[reject]` Wpis z inną wielkością liter pliku przechodzi `File.Exists` na Windows, a zwolnienie jest porządkowe — skutek to czerwony test strażnika na repo z czytelnym komunikatem, nie cicha dziura; cztery wpisy są pod kontrolą.
  - `[low]` `[reject]` Wpis, którego klasa nie używa już API z flagą — jak wiersz 4 (celowy wpis `Win32MonitorLookupTests`).
  - `[low]` `[reject]` `SystemEvents` osiągnięte tylko przez literał (`Type.GetType("…")`) — plan przypina widok kodu bez literałów dla nowych API (Code Map), a repo używa `typeof`/nazw w kodzie; brak takiego użycia w App.Tests.
  - `[low]` `[reject]` API wykrywane na plik, nie na klasę, przy wielu klasach w jednym pliku — istniejące zachowanie strażnika (DW-407), nie skutek tej zmiany; w App.Tests brak takiego pliku z wyjątkiem.
  - `[low]` `[reject]` Klasa częściowa albo zagnieżdżona z wpisem — pre-existing, to punkt (1) i (2) DW-407.
  - `[low]` `[reject]` Test przypinający cztery nazwy — jak wiersz 2.
  - Verification Gap: brak uwag.
  - Intent Alignment Auditor (5 rozbieżności; opis, bez szkody):
  - `[false]` `[reject]` Wzorzec okna message-only szerszy niż `CreateWindowEx`/`HWND_MESSAGE` (`HwndSource`, `MessageOnlyWindow`) — plan uzasadnia: repo tworzy okno przez `HwndSource`, a dosłowne nazwy stoją tylko w komentarzach i `NativeMethods.txt`; bez tego strażnik nie złapałby okna.
  - `[false]` `[reject]` Wpis dla klasy niezłapanej (`Win32MonitorLookupTests`) — verify (2) wymaga cechy albo wpisu dla każdej z czterech klas.
  - `[false]` `[reject]` Oczekiwania intencji są na runnerze, a diff zmienia powierzchnię statyczną — intencja sama oddaje wynik na runnerze odbiorowi U1; wiersze `Live` planu są `not-applicable`.
  - `[false]` `[reject]` DW-411 `done` przy niezweryfikowanym ryzyku runnera — jak wiersz 8.
  - `[false]` `[reject]` Mutacja przez zmianę klucza zamiast usunięcia — jak wiersz 10.
  - Nagłówek: low 17 = 9 (Blind: wiersze 1–6, 9–11 bez 7, 8 → 9 z patch) + 8 (Edge); false 7 = 2 (Blind) + 5 (Intent). Patchowane: 1 grupa (wiersz 5 Blind + wiersz 1 Edge).

## Design Notes

**Maszyna planu:** ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`).

**Wariant: lista wyjątków, nie cecha (2026-12-03 (auto), Plan 2.16).** Kryterium ticketu: czy klasa potrzebuje sesji interaktywnej. Sesja interaktywna jest potrzebna do wejścia (`SendInput`), foregroundu i widocznego okna (badanie `research-headless-tests-nightly-smoke.md:67`, `:99`). Żadna z czterech klas tego nie robi:
- `PowerNotificationsHarnessTests`: okno message-only (`HWND_MESSAGE`) nie jest widoczne i nie bierze foregroundu; komunikaty idą przez `SendMessage` z wątku okna, a `SystemEvents` przez refleksję (`OnPowerModeChanged`). Echo `RegisterPowerSettingNotification` to usługa zasilania systemu, nie pulpit.
- `SessionEndSignalSourceTests`: `SetProcessShutdownParameters` procesu testów i `SystemEvents` przez refleksję (`OnSessionEnding`, `OnSessionEnded`); żadnego okna własnego.
- `SystemEventsDisplayChangeSourceTests`: `SystemEvents` przez refleksję (`OnDisplaySettingsChanged`); ekran nietknięty (komentarz klasy, linie 8-13).
- `Win32MonitorLookupTests`: tylko odczyt `GetSystemMetrics` i monitora głównego; sesja bez ekranu daje `null` i test kończy się bez asercji (linie 21-25).
Dodatkowo opiekunowie obrazów mówią, że runner `windows-latest` ma sesję interaktywną (badanie `:103`, `:185`, źródła [22][23]), bez gwarancji GitHuba. Cecha `Desktop` wyjęłaby z bramki testy plumbingu DW-1, DW-40 i DW-328 bez powodu. Wyniku na runnerze build nie daje (brak pushu): sprawdza go odbiór U1. Czerwień tam zmienia wariant tej jednej klasy na cechę (nowy wpis DW).

**Wynik strażnika co do klasy (oczekiwany po zmianie, bez listy wyjątków):** `PowerNotificationsHarnessTests` złapana (`SystemEvents`, `message-only window`); `SessionEndSignalSourceTests` złapana (`SystemEvents`); `SystemEventsDisplayChangeSourceTests` złapana (`SystemEvents`); `Win32MonitorLookupTests` niezłapana (brak API z listy). `RegisterPowerSettingNotification` nie ma dziś trafień w kodzie App.Tests (tylko komentarze; woła go `src/`), więc dowodem tej pozycji są testy w pamięci. Dev potwierdza ten wynik próbą mutacji i zapisuje go w Implementation Notes.

**Wpis dla klasy niezłapanej.** Verify (2) wymaga cechy albo wpisu dla każdej z czterech klas, więc `Win32MonitorLookupTests` dostaje wpis z powodem, który mówi, że strażnik jej dziś nie łapie. Test poprawności listy nie wymaga trafienia API, tylko istniejącej klasy testowej bez cechy.

**Powody wpisów (tekst w kodzie, po angielsku):**

```csharp
new("PowerNotificationsHarnessTests.cs", "PowerNotificationsHarnessTests",
    "2026-12-03 (auto), Plan 2.16, DW-411: a message-only window (HWND_MESSAGE, never visible), RegisterPowerSettingNotification on it and SystemEvents; messages come from SendMessage and reflection, no input, no foreground, so no interactive session is needed"),
new("SessionEndSignalSourceTests.cs", "SessionEndSignalSourceTests", "... SetProcessShutdownParameters of the test process and SystemEvents driven by reflection; no window of its own ..."),
new("SystemEventsDisplayChangeSourceTests.cs", "SystemEventsDisplayChangeSourceTests", "... SystemEvents driven by reflection; the screen is not touched ..."),
new("Win32MonitorLookupTests.cs", "Win32MonitorLookupTests", "... reads system metrics and the primary monitor only; null without a display; the guard does not catch it today, the entry records the review of DW-411"),
```

**Wzorzec okna message-only.** `\b(?:CreateWindowEx\w*|HWND_MESSAGE|HwndSource|MessageOnlyWindow)\b`: `CreateWindowEx`/`HWND_MESSAGE` z ticketu; `HwndSource`, bo tak repo tworzy okno (WPF, `MessageOnlyWindow.cs:22`); `MessageOnlyWindow`, bo pomocnik w osobnym pliku jest luką DW-407 (1). `HwndSourceHook`, `HwndSourceParameters` i `HwndMessage` nie pasują (`\b`).

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.DesktopTraitGuardTests"` -- expected: kod 0; potem próba mutacji (wpis `PowerNotificationsHarnessTests` usunięty): kod różny od 0 z nazwą klasy; po przywróceniu: kod 0. Logi `2.16-dev-test-<k>.log`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.16` -- expected: `GATE PASS`, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110`; jeden bieg, bez powtórki po czerwieni.
- `git diff --stat d14b1234b729328a37ec48ea17a4c724a7e5e0ec` -- expected: tylko `DesktopTraitGuardTests.cs`, `deferred-work.md`, ten plan.
- `git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: `i/lf w/lf`.

Każdą komendę zapisz w `## Implementation Notes`: komenda, kod wyjścia, commit, ścieżka logu.

**Live (not-applicable: live checks off):**
- Wynik czterech klas na runnerze `windows-latest` (`ci.yml`, `release.yml`): `not-applicable`, powód `brak pushu w buildzie`; sprawdza go odbiór U1.
- Brak innych punktów żywych w tickecie: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (Dev 2.16, 2026-12-03, ran on ALDER). Poprzedni wpis etapu planu: ready-for-dev (HALT po planowaniu), render skilla przez `tools/render-skill-retry.py` po `[WinError 5]`.

**Zmiana:** strażnik L0 (`DesktopTraitGuardTests`) zna trzy nowe API Win32 (`SystemEvents`, `RegisterPowerSettingNotification`, okno message-only); klasa testowa bez cechy `Desktop`, która ich używa, ma wpis na jawnej liście `DesktopTraitExceptions` (cztery klasy z DW-411, powody `2026-12-03 (auto)`); wpis zwalnia tylko z tych trzech API, nigdy z API ticketu 2.2. Wariant `(auto)`: lista wyjątków, bez cechy `Desktop`; `desktopExcluded` zostaje 110. DW-411 `done 2026-12-03` z aktualnym powodem (od 2.9 `release.yml` woła bramkę), DW-407 z linią `Update`, `open`.

**Pliki:** `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` (lista API, lista wyjątków, `Analyze`, walidacja listy, testy w pamięci); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-411, DW-407); ten plan.

**Review (thorough, 4 soczewki):** 24 uwagi: 1 grupa zaklasyfikowana `patch` (powód wpisu bez wymaganej daty; naprawione wzorcem `^\d{4}-\d{2}-\d{2} \(auto\)` i dwoma przypadkami testu), 0 `defer`, 22 odrzucone z zapisanym powodem w `## Review Triage Log` (17 `low` i 7 `false` razem 24 wiersze, w tym 2 wiersze patchu). Patche: low 2 wiersze (1 grupa). `followup_review_recommended: false` (żaden patch `high`, mniej niż dwa `medium`).

**Weryfikacja:** zob. `## Implementation Notes`: strażnik 64 z 64 (przed i po patchu), próba mutacji czerwona z nazwą klasy, pełna bramka `GATE PASS`, `DOTNET passed=5905 failed=0 skipped=0 desktopExcluded=110` po patchu. Punkty żywe `not-applicable` (`brak pushu w buildzie`, `live checks off`).

**Ryzyka resztkowe:** wynik czterech klas na `windows-latest` (`ci.yml`, `release.yml`) nieznany; sprawdza go odbiór U1; czerwień tam: nowy wpis DW i cecha `Desktop` dla tej klasy. Znane luki strażnika (klasa częściowa, API na plik, literały) zostają w DW-407.
