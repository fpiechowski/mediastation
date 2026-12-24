---
title: 'Sonda okien strony WWW i programu ze Sklepu, którą użytkownik uruchamia na UM760'
type: feature
ticket: '3'
created: '2026-12-24'
status: built
baseline_revision: '8e7cc6cadfacfacb0f1926f800295bd10a440b52'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E01-REQ-16, INV-8

**Problem:** AD-31 stoi na dwóch założeniach, których nie sprawdzi Edge headless: że lista celów i `Browser.setWindowBounds` wystarczą dla nowego okna strony przy `--kiosk`, i że okno programu ze Sklepu da się rozpoznać po `AppUserModel.ID`. Bilety epic-wlasne-kafelki czekają na te fakty.

**Approach:** Skrypt `tools/probe-tiles.ps1` zbiera te fakty na UM760, gdy uruchomi go użytkownik. Otwiera stronę z dysku w Edge z pustym profilem i jeden program ze Sklepu, sprząta po sobie i zapisuje jeden raport JSON bez danych osobowych. Self-test sprawdza cały przebieg bez okna. Instrukcja po polsku prowadzi użytkownika.

## Boundaries & Constraints

**Always:**
- INV-8: każde dziecko inicjatywy spełnia linie Constraints specu MVP, których inicjatywa nie zmienia.
- Klient CDP to tylko `Cdp` z `tools/cdp.mjs`, w trybie `account-manual`.
- Edge startuje na nowym, pustym profilu w folderze tymczasowym, z flagami AD-1 i bez `__COMPAT_LAYER` (DW-476).
- Sonda zatrzymuje tylko procesy, które sama uruchomiła, i usuwa tylko swój folder tymczasowy.
- Raport powstaje z pól dozwolonych. Sonda nie czyta tytułów okien ani celów. Adres strony i id celu trafiają do raportu tylko jako znacznik.
- Każde czekanie ma limit. Nieudana komenda daje fakt w raporcie, a następny krok biegnie dalej.
- Skrypt działa w Windows PowerShell 5.1 i pwsh 7, a plik `.ps1` ma tylko znaki ASCII. Kod, komentarze i wyjście są po angielsku, instrukcja jest po polsku.
- Agent uruchamia tylko `-SelfTest` i testy Node na atrapach.

**Never:**
- Zmiana kodu, listy trybów i API w `tools/cdp.mjs` i `tools/cdp.d.mts` (wolno zmienić tylko komentarz o użytkownikach trybu `account-manual`).
- Zmiana `tools/MediaStation.Checks.psm1`, `tools/probe-moonlight.ps1` i plików `tools/check-*`.
- Konto Netflix, `openServiceProfile`, folder `profiles\` MediaStation.
- Nowy `ClientWebSocket` w PowerShell i nowa zależność npm.
- Edge z oknem albo z trybem `account-manual` w self-teście i w testach Node.
- Pliki `src/` i `web/` (ticket 1.1) oraz kod kafelków `website` i programów (epic-wlasne-kafelki).
- Pozycja w `tools/coverage-map.json` i nowy krok bramki: sonda nie jest checkiem.

## I/O & Edge-Case Matrix

Wiersze 1–13 to przypadki `-SelfTest`. Wiersze 14–16 to testy Node.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-16 | 1. Cały przebieg | zapisane dane okien i odpowiedzi CDP z fixture | raport ma wszystkie części, 8 linii `STEP ... PASS`, kod 0 | — |
| E01-REQ-16 | 2. Raport bez danych osobowych | dane okien ze ścieżką profilu użytkownika, nazwą komputera i `file:///C:/Users/<imię>/...` | w tekście raportu nie ma żadnej z tych wartości | — |
| E01-REQ-16 | 3. Przeciek mimo znaczników | raport z podstawioną nazwą użytkownika | plik raportu nie powstaje, linia `PROBLEM leak at <ścieżka JSON>` bez wartości, kod 1 | — |
| E01-REQ-16 | 4. Bramka | proces potomny bez `-Manual` i bez `MS_FOREGROUND_LOCK_OWNER` | 8 linii `STEP <krok> COULD-NOT-RUN not-under-runner`, linia `VERDICT`, kod 2, brak raportu, nic nie startuje | — |
| E01-REQ-16 | 5. Sprzątanie po końcu | proces zastępczy z dzieckiem i folder tymczasowy | procesy zakończone, folder usunięty, krok `cleanup` PASS | — |
| E01-REQ-16 | 6. Sprzątanie po wyjątku | wyjątek w środku pomiaru | jak wiersz 5; raport ma fakty sprzed błędu, kod 1 | typ wyjątku i linia w `error` |
| E01-REQ-16 | 7. Sprzątanie po przerwaniu | `Stop()` na runspace w środku czekania (to samo co Ctrl+C) | jak wiersz 5, raport nie powstaje | — |
| E01-REQ-16 | 8. Folder nie daje się usunąć | plik w folderze jest otwarty | ponowienia do 10 s, potem krok `cleanup` FAIL, `PROBLEM` bez ścieżki użytkownika, kod 1 | — |
| E01-REQ-16 | 9. Komenda CDP zawodzi | `bounds` zwraca błąd | tekst błędu w raporcie (tylko dozwolony kształt), krok `bounds` PASS, następne kroki biegną | — |
| E01-REQ-16 | 10. Nowe okno się nie pokazuje | lista celów bez zmiany przez 5 s | `opened: false`, krok PASS, bo fakt jest zmierzony | — |
| E01-REQ-16 | 11. Program ze Sklepu nie startuje | `ActivateApplication` zwraca błąd albo okna nie ma 15 s | `hresult` albo `windowSeen: false`, krok `store-app` FAIL, raport powstaje, kod 1 | — |
| E01-REQ-16 | 12. Brak warunków | brak Edge, brak Node 22+, MediaStation działa, program ze Sklepu już otwarty, zajęty lock | linie `STEP` z powodem, kod 2, brak raportu, nic nie startuje | — |
| E01-REQ-16 | 13. Flagi Edge | profil w folderze ze spacją | argumenty równe `Get-CheckBrowserArguments` z portem 0, profil w folderze sondy, dziecko bez `__COMPAT_LAYER` | — |
| E01-REQ-16 | 14. Wyjście pomocnika Node | fałszywy serwer CDP z tytułami i ścieżką `C:\Users\<imię>` | jedna linia JSON tylko ze znacznikami, bez tytułu, adresu i ścieżki | — |
| E01-REQ-16 | 15. Pomocnik Node bez bramki | start bez `--manual` i bez zmiennej żywego biegu | `not-under-runner`, kod 2, brak połączenia | — |
| E01-REQ-16 | 16. Komendy pomocnika | każda akcja na fałszywym serwerze | tylko metody z listy w „Pomocnik Node”, nigdy `Input.*` ani `Runtime.enable` | port nie odpowiada: `ok: false`, kod 1 |

</intent-contract>

## Code Map

- `tools/probe-tiles.ps1` -- nowy plik: warunki, start Edge, okna, program ze Sklepu, sprzątanie, raport, `-SelfTest`.
- `tools/probe-tiles.mjs` -- nowy plik: pomocnik Node, jedna akcja CDP na jedno uruchomienie.
- `tools/probe-tiles.test.mjs` -- nowy plik; krok `selftests` bramki bierze go sam (`tools/*.test.mjs`).
- `tools/fixtures/probe-tiles.html` -- nowa strona testowa; `?p=start|second|new-tab|new-window` wybiera dokument.
- `tools/fixtures/probe-tiles.fixture.json` -- nowe, w całości zmyślone dane self-testu.
- `tools/probe-moonlight.ps1` -- wzór; tylko odczyt:
  - `:52-56` odmowa, `:84-125` cytowanie, start i zatrzymanie drzewa, `:127-151` typ `EnumWindows`, `:203-267` tabela wymiennych funkcji `$Io`;
  - `:309-315` kształt tekstu, `:669-709` szukanie przecieków i JSON w 5.1, `:713-719`, `:818-877` przebieg i kody;
  - `:881-908` przypadek `CASE` i reguła AST, `:1210-1377` układ self-testu z procesami bez okna i przypadkiem bramki; `:1381-1398` blok główny.
- `tools/cdp.mjs` -- tylko użycie: `Cdp.open` `:142`, reguła `account-manual` `:266-269`, `send` `:297`. Komentarz `:11-12`.
- `tools/netflix-probe-common.mjs` -- `runnerRefusal` (AD-21, jedna tabela przypadków); tylko import.
- `tools/probe-slow-netflix.mjs:1-60` -- istniejąca sonda, która łączy się trybem `account-manual` z kioskiem Edge z oknem.
- `tools/cdp.test.mjs:187-342` -- wzór fałszywego serwera CDP bez zależności.
- `tools/MediaStation.Checks.psm1` -- tylko użycie: `Test-UnderRunner` `:2318`, `Write-UnfinishedSteps` `:2150`, `Write-StepResult` `:2056`, `Wait-ForegroundLock` `:401`, `Set-ChecksPSModulePath` `:322`, `Get-CheckBrowserArguments` `:1419`, `Start-CheckChildProcess` `:1512` (argumentów nie cytuje), `Get-CheckEdgeExe` `:1977`, `Get-ProfileProcesses` `:265`, `Invoke-RunCleanup` `:2281`, `Write-CaseResult` `:2357`. `Join-CheckCommandLine` nie jest eksportowana.
- `tools/run-all-check-selftests.ps1:3`, `:10-14`, `:77-80` -- lista `$script:NamedSelfTestFiles` i opis, który nazywa jej pliki.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:36-45` -- test wpisu `probe-moonlight`; obok niego dochodzi `probe-tiles`.
- `src/MediaStation.App/Platform/Window/WindowInfo.cs`, `WindowTreePicker.cs` -- co produkt wie o oknie (pid, klasa, widoczność, właściciel, drzewo od `rootPid`); raport ma te same cechy. Tylko odczyt.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-19 (tryb `account-manual`), AD-20 `:1185`, AD-31 `:1803`, drzewo źródeł `:1980`, reguła „Zmiana AD w budowie” `:1921`; obok `.memlog.md`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/fixtures/probe-tiles.html` -- dodaj stronę bez zasobów z sieci, z krótkim tekstem i numerem dokumentu z `?p=` -- strona testowa z dysku.
- [x] `tools/probe-tiles.mjs` i `tools/probe-tiles.test.mjs` -- zbuduj pomocnika według „Pomocnik Node” i testy wierszy 14–16 na fałszywym serwerze -- jedyna droga do CDP.
- [x] `tools/fixtures/probe-tiles.fixture.json` -- dodaj okna, odpowiedzi pomocnika i program ze Sklepu dla całego przebiegu -- „zapisane dane” self-testu.
- [x] `tools/probe-tiles.ps1` -- zbuduj cienki przebieg przez wszystkie warstwy: parametry, `$Steps`, odmowa, tabela `$Io`, 8 kroków, raport, `-SelfTest` na fixture -- tracer bullet.
- [x] `tools/probe-tiles.ps1` -- dodaj warunki, sprzątanie, szukanie przecieków, prawdziwe odczyty Win32 i przypadek `CASE` dla każdego wiersza 1–13, także prawdziwe funkcje na procesach bez okna -- przegląd 1.2 znalazł żywy kod bez testu.
- [x] `tools/run-all-check-selftests.ps1` -- dopisz `probe-tiles` na końcu listy i popraw opis -- self-test wchodzi do bramki.
- [x] `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- dodaj test, że `-List` zawiera `probe-tiles` -- usunięcie wpisu daje czerwony test.
- [x] `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md` -- napisz instrukcję według „Instrukcja” -- E01-REQ-16.
- [x] `tools/cdp.mjs`, `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` obok niego -- zapisz zbudowaną sondę: komentarz `:11-12` i AD-19 wymieniają `probe-tiles.mjs` jako użytkownika trybu `account-manual`; AD-20 `:1185` ma czwarty plik z nazwy; AD-31 „Sonda kafelków” i drzewo źródeł mają `[zbudowane, ticket 1.3, <data> (auto)]`; wpis `event` w `.memlog.md`. Znacznik w nagłówku AD-31 i oba `[ZAŁOŻENIE ...]` zostają -- decyzja epiki o AD budowanym w części.

**Acceptance Criteria:**
- E01-REQ-16: WHEN `tools/run-all-check-selftests.ps1` biegnie, the skrypt shall wypisać `PASS probe-tiles [5.1]` i `PASS probe-tiles [7]`.
- E01-REQ-16: The self-test shall nie uruchamiać Edge ani programu ze Sklepu, nie używać sieci poza 127.0.0.1 i nie czytać `%LOCALAPPDATA%\MediaStation`.
- E01-REQ-16: The źródło sondy shall nie zawierać odczytu tytułu okna, `openServiceProfile` ani ścieżki `profiles\`; pilnuje tego przypadek AST self-testu, także na próbce z zakazanym użyciem.
- E01-REQ-16: WHEN użytkownik czyta `sonda-kafelkow-um760.md`, the instrukcja shall podać kolejno: warunki, zamknięcie MediaStation, komendę, co widać na ekranie, miejsce raportu, co oddać i powrót do MediaStation.
- INV-8: The gałąź shall nie zmieniać plików z listy **Never** (`git diff --stat <baseline>`).

## Implementation Notes

Budowa 2026-12-24 (auto), ran on ALDER (B760 Pro RS/D4). Sesja budowała sama, bez osobnego agenta od kodu.

- `open-tab` i `open-window` działają na stronie `start`, a gdy jej nie ma, na `second`. Plan mówi „ze strony `start`”; zapasowa strona ratuje fakty, gdy droga wstecz zawiedzie.
- Po przeglądzie: `back` działa tylko na `second`. Krok ma FAIL, gdy komenda nie miała strony (`noPage`). `edge` wymaga udanego `open-start`, a `history` udanego `go-second`. To doprecyzowuje punkt 3 z Design Notes: błąd komendy CDP zostaje faktem, brak strony nim nie jest.
- Raport ma dwa pola ponad opis z planu: `storeApp.newShownWindows` (liczba nowych okien, gdy żadne nie pasuje do programu) i powód braku odpowiedzi w `error`. `targets` jest `null`, gdy pomocnik nie odpowiedział.
- Windows PowerShell 5.1 zapisuje pusty wynik potoku jako `{}` w JSON, więc `bounds.page` wybiera pętla.
- Reguła AST znalazła własne próbki self-testu, więc próbki są składane z dwóch części.
- Sonda zatrzymuje pid programu ze Sklepu tylko wtedy, gdy proces wystartował po aktywacji. Okno ukryte przez DWM (`cloaked`) liczy się jako program dopiero po 15 s bez innego okna.
- Bramka 1 znalazła błąd w kodzie sondy: reguła `lock-callers` w `check-checks-module.ps1` chce, żeby wynik `Wait-ForegroundLock` zatrzymał bieg. Poprawka `c112013c` przypisuje powód i sprawdza go, jak `probe-moonlight.ps1`. Przyczyna jest w kodzie, więc wpis DW nie powstał.
- Merge `master` do gałęzi: `cc8c02a4` (`master` `810a240c`, czyli `1d771fd8` i jeden commit z lustrem statusów). Jeden konflikt, w `.memlog.md`: oba wpisy zostają. `web/package-lock.json` się nie zmienił, więc `npm ci` nie był potrzebny.
- Uchybienie w kolejności: pierwszy bieg `node --test tools/probe-tiles.test.mjs` (7 z 7, ok. 1 s) ruszył przed sprawdzeniem mutexu bramki. Późniejsze sprawdzenie pokazało, że mutex trzyma inna sesja, więc ten bieg mógł iść obok bramki (DW-494). Każdy następny bieg testów sprawdzał mutex przed startem.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 31 findings — high 0, medium 10, low 17, false 4, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind 1: kroki `edge`, `history`, `new-tab` i `new-window` mają PASS, gdy komenda nie miała strony i nic nie zmierzono — potwierdzone: `answered` nie patrzy na wynik komendy. Poprawka: pomocnik daje `noPage`; krok bez strony ma FAIL; `edge` wymaga udanego `open-start`, `history` udanego `go-second`.
  - `[medium]` `[patch]` Blind 2: `bounds.coversMonitor` może być fałszywie `true`, gdy nowe okno nie ma nowego uchwytu, bo liczy się kiosk — potwierdzone w `Invoke-ProbeBoundsStep`. Poprawka: dla `new-window` bez uchwytu `null`.
  - `[low]` `[reject]` Blind 3: Kalkulator, który działa w tle bez okna, zostaje po sondzie — możliwe, ale mało prawdopodobne (użytkownik zamyka Kalkulator); sonda mówi „Close it by hand”, instrukcja też; zamknięcie cudzego okna wymaga nowego wywołania Win32.
  - `[medium]` `[patch]` Blind 4: gdy żadne okno nie pasuje do programu, raport nie odróżnia „brak okna” od „okna nie da się rozpoznać” — potwierdzone. Poprawka: liczba `newShownWindows`, bez danych innych programów.
  - `[low]` `[reject]` Blind 5: jeden wyjątek pomija wszystkie dalsze pomiary, także program ze Sklepu — tak mówi wiersz 6 macierzy (raport ma fakty sprzed błędu); wyjątek poza komendą CDP jest mało prawdopodobny, a poprawka dodaje gałęzie.
  - `[low]` `[reject]` Blind 6: granice CDP (DIP) i prostokąty Win32 (piksele) nie dają się porównać — fakty AD-31 to `windowState`, lista celów i `coversMonitor`, każdy z jednego źródła; skala monitora to nowe wywołanie Win32.
  - `[low]` `[patch]` Blind 7: raport nie mówi, dlaczego pomocnik nie odpowiedział, a pusta lista celów wygląda jak brak odpowiedzi — potwierdzone. Poprawka: `error` ma `timeout`, `exit <n>` albo `no JSON`; `targets` jest `null` bez odpowiedzi.
  - `[low]` `[patch]` Blind 8: `openMs` liczy się od końca komendy i wygląda jak czas otwarcia strony — potwierdzone. Poprawka: zegar rusza przed komendą, nagłówek skryptu mówi, że to górna granica.
  - `[low]` `[patch]` Blind 9: żaden test nie wiąże wyjścia pomocnika z odczytem w PowerShell — nazwy pól dziś się zgadzają, ale tylko na oko. Poprawka: test Node porównuje pola prawdziwego pomocnika z fixture, który czyta self-test.
  - `[low]` `[reject]` Blind 10: nazwa użytkownika albo komputera równa słowu raportu (`app`, `start`, `new`) blokuje każdy raport — to mało prawdopodobne; ten sam przegląd ma sonda Moonlight; wyjątki dla słów osłabiają ochronę.
  - `[low]` `[patch]` Blind 11: instrukcja przerwania pomija program ze Sklepu — potwierdzone. Poprawka: punkt 5 mówi, żeby go zamknąć.
  - `[low]` `[patch]` Blind 12: zginęły przecinki na listach w AD-20 i w nagłówku `run-all-check-selftests.ps1` — potwierdzone. Poprawka: przecinki.
  - `[medium]` `[patch]` Edge 1: to samo co Blind 1 — ta sama poprawka.
  - `[medium]` `[patch]` Edge 2: po nieudanym `go-second` akcja `back` cofa stronę `start` na `about:blank` i traci stronę testową — potwierdzone w `targetOf`. Poprawka: `back` działa tylko na `second`.
  - `[medium]` `[patch]` Edge 3: inna nowa strona (np. okno `edge://`) zostaje wzięta za otwartą kartę albo okno — potwierdzone, filtr nie patrzy na znacznik. Poprawka: liczy się tylko strona ze znacznikiem kroku.
  - `[medium]` `[patch]` Edge 4: to samo co Blind 2 — ta sama poprawka.
  - `[low]` `[reject]` Edge 5: dwie strony, które nie odpowiadają, przekraczają limit 30 s pomocnika — strony to statyczne pliki z dysku, więc to mało prawdopodobne; poprawka dodaje termin i gałąź.
  - `[low]` `[reject]` Edge 6: okno powitalne bez AUMID kończy czekanie za wcześnie — okno powitalne UWP siedzi w ramce z AUMID; poprawka zmienia też `windowMs`.
  - `[low]` `[reject]` Edge 7: zły `-OutDir` albo błąd `Add-Type` daje surowy błąd bez linii `STEP` — to głośny błąd przed startem czegokolwiek; instrukcja nie używa `-OutDir`.
  - `[medium]` `[patch]` Weryfikacja 1: żaden test nie sprawdza, że pomocnik dostaje `--manual` — usunięcie linii psuje cały bieg na UM760. Poprawka: trzecie wywołanie w przypadku z prawdziwym pomocnikiem.
  - `[low]` `[patch]` Weryfikacja 2: `coversMonitor` nigdy nie jest sprawdzane jako `false` — poprawka: asercja i przypadek okna bez uchwytu.
  - `[low]` `[patch]` Weryfikacja 3: żaden test nie sprawdza, że nazwa użytkownika trafia do przeglądu — poprawka: drugi bieg z podstawioną nazwą.
  - `[low]` `[patch]` Weryfikacja 4: żaden test nie sprawdza, że strona testowa jest tam, dokąd idzie pomocnik — poprawka: `existsSync` w teście Node.
  - `[low]` `[patch]` Weryfikacja 5: `live-windows-are-read` przechodzi dla pustej listy — poprawka: więcej niż jedno okno z `pid` i `hwnd`.
  - `[medium]` `[patch]` Weryfikacja, inne: krok ma PASS przy `ok: false` — to samo co Blind 1.
  - `[false]` `[reject]` Intencja 1: testy ćwiczą atrapy, nie prawdziwy pulpit — intencja zostawia punkty żywe użytkownikowi („Punkty żywe: not-applicable”).
  - `[medium]` `[patch]` Intencja 2: okna programu bez znanych identyfikatorów nie trafiają do raportu — to samo co Blind 4.
  - `[low]` `[patch]` Intencja 3: ścieżka od prawdziwego pomocnika do odczytu w PowerShell nie jest testowana — to samo co Blind 9.
  - `[false]` `[reject]` Intencja 4: sprzątanie zatrzymuje też program ze Sklepu — intent-contract każe zatrzymać procesy, które sonda uruchomiła, i tylko je.
  - `[false]` `[reject]` Intencja 5: nowa karta i wpisy w architekturze wychodzą poza intencję — plan je wymaga (zadania i Design Notes, punkt 7), a kod nie zmienia przez to żadnego zachowania produktu.
  - `[false]` `[reject]` Intencja 6: nowe okno otwiera wstrzyknięte `window.open`, a strona testowa przychodzi przez `Page.navigate` — kod biegnie w stronie z gestem użytkownika, a start jest taki jak w produkcie (Design Notes, punkt 6).

## Design Notes

**Decyzje (auto), 2026-12-24, plan 1.3, ran on ALDER (B760 Pro RS/D4):**

1. **Tryb CDP to `account-manual` (pytanie z Notes ticketu).** Tryb pasuje, więc plan nie kończy się `blocked`. Reguła trybu w kodzie to: bez `Input.*` i bez `Runtime.enable`, każda inna komenda przechodzi, adres jest dowolny. Sonda potrzebuje dokładnie tego: `Browser.*`, historii, `Page.close` i strony `file://`. Tryb służy sondom, które uruchamia człowiek, a `probe-slow-netflix.mjs` już łączy się nim z kioskiem Edge z oknem. Profil sondy jest pusty, więc nie ma konta, którego tryb musiałby bronić. `fixture` odpada, bo AD-19 daje go tylko L3. `account-read` odpada, bo wymaga originu https i nie zna `Browser.setWindowBounds`. AD-19 dostaje tylko nowego użytkownika trybu; lista trybów i reguły zostają.
2. **Ryzyko `medium`, a nie `low`:** jak w 1.2 raport ma trafić do repo, które jest dziś publiczne. Sonda też zatrzymuje procesy i usuwa folder na maszynie użytkownika.
3. **Kroki:** `$Steps = @('edge', 'history', 'new-tab', 'new-window', 'bounds', 'close-window', 'store-app', 'cleanup')`. PASS znaczy „fakt zmierzony”, a nie „fakt zgodny z założeniem”. FAIL znaczy, że faktu nie ma: pomocnik nie odpowiedział, okno programu się nie pokazało, nie ma okna do pomiaru (`bounds` i `close-window` bez żadnej nowej strony) albo coś zostało po sprzątaniu. Kod 0: wszystkie PASS. Kod 1: krok FAIL albo przeciek. Kod 2: sonda nie mogła biec.
4. **Parametry:** `-Manual`, `-SelfTest`, `-StoreApp` (AUMID, domyślnie `Microsoft.WindowsCalculator_8wekyb3d8bbwe!App`), `-OutDir`, `-LockWaitMinutes` (240). Kalkulator, bo jego okno należy do `ApplicationFrameHost`: to przypadek, o który pyta AD-31. Sonda nie zadaje pytań i trwa ok. 1–2 minut.
5. **Podział pracy:** PowerShell startuje Edge, czyta okna i sprząta. Node wykonuje jedną akcję CDP i kończy się. PowerShell robi migawkę okien po każdej akcji. Pomocnik nie trzyma stanu, więc przerwanie zostawia tylko Edge, a jego zna PowerShell.
6. **Start jak w produkcie:** `Get-CheckBrowserArguments` z portem 0 i `about:blank`, port z `DevToolsActivePort` profilu (limit 30 s), potem `Page.navigate` na stronę testową. Dzięki temu historia pokaże, czy `about:blank` zostaje jako pierwszy wpis. To rozstrzyga, kiedy `NavigateBack` zwraca `atFirstPage`.
7. **Przebieg:** `edge`: migawka po starcie i po otwarciu strony. `history`: przejście na `second` z gestem, historia, `Page.navigateToHistoryEntry` wstecz, historia. `new-tab`: `window.open` bez cech. `new-window`: `window.open` z `popup,width=800,height=600`. `bounds`: `Browser.setWindowBounds` z `windowState: fullscreen` na oknie `new-window`, a gdy go nie ma, na `new-tab`; granice przed i po. `close-window`: `Page.close` obu nowych stron i okno na wierzchu po każdym zamknięciu. Po każdej akcji sonda czeka do 5 s na zmianę listy celów, potem 1 s.
8. **Okna:** wspólny opis okna ma znacznik `<window-n>`, klasę, `visible`, `minimized`, `cloaked` (DWM), `hasOwner`, `coversMonitor`, prostokąt, `foreground`, `inRootTree` (drzewo od pid startu), `sameProfile` (linia poleceń z profilem sondy) i `aumid`. Sonda opisuje tylko okna procesów swojego Edge i swojego programu. Okien innych programów nie zapisuje.
9. **`AppUserModel.ID`:** `SHGetPropertyStoreForWindow` i klucz `{9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3}, 5`. AUMID żądanego programu trafia do raportu dosłownie, każdy inny jako kształt.
10. **Program ze Sklepu:** `IApplicationActivationManager.ActivateApplication` zwraca pid. Raport ma `hresult`, czas do okna, nazwę procesu okna, `windowPidIsActivatedPid`, `aumidMatches` i to, czy okno `Windows.UI.Core.CoreWindow` w środku należy do zwróconego pid. Sonda zatrzymuje ten pid tylko wtedy, gdy proces wystartował po aktywacji. Raport mówi też, czy okno ramki znika po końcu procesu.
11. **Sprzątanie** to jedna funkcja w `finally` wokół pomiaru, przed zapisem raportu, więc raport ma jej wynik. Kolejno: program ze Sklepu, drzewo procesu startu, każdy proces z `Get-ProfileProcesses` dla profilu sondy (Edge może odłączyć proces od drzewa), folder tymczasowy z ponowieniami do 10 s. Sonda usuwa folder tylko wtedy, gdy leży wprost w folderze tymczasowym Windows i ma nazwę `probe-tiles-<guid>`, którą sama nadała.
12. **Ochrona danych, dwie warstwy jak w 1.2:** pola dozwolone, a przed zapisem przegląd każdego tekstu: nazwa użytkownika i komputera (całe słowa), `\Users\` i `/Users/`, `file:`, `http`, uuid i 32 lub więcej znaków hex. Id celu zmienia się w `<target-n>`, ten sam w całym raporcie.
13. **Powody przy kodzie 2:** brak Edge `no-hardware:edge`, brak Node 22+ `no-hardware:node` (oba `NOT-APPLICABLE`); MediaStation działa albo program ze Sklepu jest już otwarty `busy`, zajęty lock `lock` (oba `COULD-NOT-RUN`). Edge użytkownika może działać: sonda ma inny profil.
14. **Powtórzenie zamiast wspólnego kodu:** małe funkcje (kształt tekstu, przeglądanie raportu, JSON w 5.1, cytowanie, zatrzymanie drzewa) powtarzamy z `probe-moonlight.ps1`. Wspólne miejsce to moduł, który importuje każdy check, a obie sondy są jednorazowe.

**Pomocnik Node:** `node tools/probe-tiles.mjs --manual --port <n> <akcja> [--page <znacznik>]`. Najpierw `runnerRefusal`. Bierze `/json/list`, wybiera stronę po znaczniku i otwiera jej `webSocketDebuggerUrl`, jak produkt. Metody: `Page.navigate`, `Runtime.evaluate` (z `userGesture`), `Page.getNavigationHistory`, `Page.navigateToHistoryEntry`, `Page.close`, `Browser.getWindowForTarget`, `Browser.setWindowBounds`. Akcje:

| Akcja | Co robi |
| --- | --- |
| `targets` | lista celów; dla każdej strony `windowId`, granice, historia |
| `open-start`, `go-second`, `back` | nawigacja, przejście z gestem, wpis wstecz |
| `open-tab`, `open-window` | `window.open` ze strony `start` |
| `bounds`, `close` | pełny ekran i zamknięcie strony `--page` |

Znacznik adresu: `start`, `second`, `new-tab`, `new-window`, `blank` (`about:blank`), `edge` (`edge://`), `other`. Wyjście to jedna linia JSON. Kod 0: akcja dała wynik (także `ok: false` z błędem CDP). Kod 1: brak połączenia. Kod 2: odmowa.

Raport (`%LOCALAPPDATA%\MediaStation\logs\tiles-probe-<data>\tiles-probe-report.json`, UTF-8 bez BOM), skrót:

```json
{ "schemaVersion": 1, "machine": { "board": "F7BSI", "windows": "10.0.26300" }, "edge": { "version": "158.0.0.0" },
  "newWindow": { "opened": true, "openMs": 420,
    "targets": [ { "id": "<target-3>", "type": "page", "page": "new-window", "windowId": 2, "history": { "count": 1, "index": 0 } } ],
    "windows": [ { "id": "<window-2>", "class": "Chrome_WidgetWin_1", "visible": true, "coversMonitor": false, "inRootTree": true } ] },
  "bounds": { "page": "new-window", "before": "normal", "after": "fullscreen", "error": null, "coversMonitor": true },
  "storeApp": { "requested": "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "windowProcess": "ApplicationFrameHost", "windowPidIsActivatedPid": false, "aumidMatches": true },
  "cleanup": { "edgeLeft": 0, "storeAppLeft": false, "folderRemoved": true } }
```

**Instrukcja** (po polsku, krótkie kroki, komendy do skopiowania, linie skryptu cytowane po angielsku z wyjaśnieniem; wzór: `sonda-moonlight-um760.md`):
- Warunki: cały folder `tools` z repo na UM760, Node 22 lub nowszy (`node --version`), klawiatura, zwykła konsola (nie administrator), zamknięty Kalkulator. Najlepiej zaraz po sondzie Moonlight: MediaStation jest wtedy już zamknięta.
- Zamknięcie MediaStation i powrót do niej: te same komendy co w instrukcji sondy Moonlight.
- Start: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual`.
- Co widać: strona testowa na pełnym ekranie, druga strona, nowa karta, małe okno, które robi się duże, potem Kalkulator. Wszystko zamyka się samo po 1–2 minutach. Nie dotykaj klawiatury ani myszy.
- Przerwanie: Alt+Tab do konsoli i Ctrl+C. Sonda wtedy sprząta, ale nie zapisuje raportu. Nie zamykaj okna konsoli w trakcie: sprzątanie wtedy nie biegnie. Gdy tak się stanie, zamknij stronę testową przez Alt+F4 i usuń folder `%TEMP%\probe-tiles-*`.
- Brak Kalkulatora: `-StoreApp` z AUMID z listy `Get-StartApps | Where-Object AppID -like '*!*'`.
- Oddanie: tylko plik `tiles-probe-report.json`, po przejrzeniu. Na końcu tabela kodów 0, 1 i 2 z powodami i tym, co zrobić.

## Verification

**Commands (dev zapisuje każdą z kodem wyjścia i commitem):**
- `node --test tools/probe-tiles.test.mjs tools/cdp.test.mjs` -- expected: kod 0, bez pominięć
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS`, bez `CASE FAIL`
- `pwsh -NoProfile -File tools/probe-tiles.ps1 -SelfTest` -- expected: to samo; każda edycja poniżej 30 s (DW-535)
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- expected: kod 0, ostatnia linia `probe-tiles`
- `uv run _bmad/method/scripts/tickets.py --project-root . status` -- expected: plik instrukcji w folderze epiki nie daje nowego wpisu w `problems`
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.3` -- expected: `GATE PASS`, w `selftests.log` linie `PASS probe-tiles [5.1]` i `[7]`; raz, w tle, limit 60 min. Bramka zawiera `dotnet test` z filtrem `Category!=Desktop` i `check-checks-module.ps1 -NoDesktop`, więc nie uruchamiaj ich osobno.

**Wyniki (dev, 2026-12-24, ran on ALDER):**

Po poprawkach z przeglądu, przed merge (Ticket Lead wstrzymał wtedy bramki i pełne testy, a wąski self-test własnej sondy dopuścił; mutex bramki trzymała inna sesja):
- `pwsh -NoProfile -File tools/probe-tiles.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (55 cases)`, 44 s na obciążonej maszynie, drzewo commitu `53d7755c`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -SelfTest` -- kod 0, 55 przypadków, 13 s, to samo drzewo
- `node --test tools/probe-tiles.test.mjs` -- kod 0, 10 z 10, to samo drzewo

Po merge, na `cc8c02a4`:
- `node --test tools/probe-tiles.test.mjs tools/cdp.test.mjs` -- kod 0, 105 z 105, bez pominięć
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -SelfTest` -- kod 0, 55 przypadków, 7 s
- `pwsh -NoProfile -File tools/probe-tiles.ps1 -SelfTest` -- kod 0, 55 przypadków, 8 s
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- kod 0, ostatnia linia `probe-tiles`
- `uv run _bmad/method/scripts/tickets.py --project-root . status` -- kod 0, brak klucza `problems`
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.3` -- kod 1, ostatnia linia `GATE FAIL`, 2081 s. Czerwone: `check-checks-module [5.1]` i `[7]`, przypadek `lock-callers`. Wyjście: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\1.3-dev-gate-1.log`.

Po poprawce, drzewo commitu `c112013c`:
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 129 s
- self-test sondy w 5.1 (9 s) i w pwsh 7 (10 s) -- kod 0, po 55 przypadków
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.3` na `c112013c` -- kod 0, ostatnia linia `GATE PASS`, 2035 s. `failed=0` we wszystkich liniach `RUNNER`; `DOTNET passed=6537 failed=0 desktopExcluded=110`. W `selftests.log` (`C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\1.3-gate\selftests.log`): `PASS probe-tiles [5.1] 6.8 s` i `PASS probe-tiles [7] 6.7 s`. Wyjście: `...\mediastation-briefs\1.3-dev-gate-2.log`.
- INV-8: `git diff --name-only 810a240c c112013c` nie ma plików z listy **Never**; `tools/cdp.mjs` ma tylko zmianę komentarza.

**Live (not-applicable: live checks off):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual` na UM760: 8 linii `STEP ... PASS`, kod 0, raport bez danych osobowych, po biegu nie ma okna sondy ani folderu `%TEMP%\probe-tiles-*`. Uruchamia tylko użytkownik.

**Manual checks (if no CLI):**
- Instrukcja: przeczytaj ją obok kodu. Każda komenda, linia skryptu i powód brzmi w obu tak samo.

### Merge of master 2026-12-24

Sesja dev 1.3 #2, ran on ALDER (B760 Pro RS/D4).

- Commit merge: `04a161ef3cacc585abc85472ce7fff5ed70ceb29`. Rodzice: `b1a564a3` (gałąź ticketa) i `2b74f611` (`master`). Baza: `810a240c`.
- Konflikt, jeden plik: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md`. Plik jest append-only. Zostały obie strony: najpierw wpis gałęzi (sonda kafelków), potem cztery wpisy `master`. Usunięte zostały tylko znaczniki konfliktu.
- `architecture-mediastation.md` scalił się bez konfliktu. Linie zmienione przez gałąź (5 dodanych, 5 usuniętych) i przez `master` (45 dodanych, 11 usuniętych) są w wyniku bez zmian.
- `deferred-work.md`: gałąź go nie zmieniła. Plik jest taki sam jak na `master`.
- Przegląd `bmad-review` nie biegł: lista konfliktów nie ma pliku spoza `_bmad-output/`. Nie ma nowych wpisów `DW`.

**Komendy:**
- `git merge-base --is-ancestor ef014b77a39130d894826f1c9cc5c70b5fe988f0 HEAD` -- kod 0, na `b1a564a3`
- `git merge --no-edit master` -- kod 1 (konflikt wyżej), na `b1a564a3`
- `git diff --name-only --diff-filter=U` po rozwiązaniu, przed commitem merge -- brak linii
- `git diff --check` i `git diff --cached --check`, przed commitem merge -- kod 0, brak linii
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>|\|\|\|\|\|\|\|)( |$)" -- <plik z konfliktem>`, przed commitem merge -- kod 1, brak trafień
- `git commit --no-edit --cleanup=strip` -- kod 0, powstał `04a161ef`
- `git merge-base --is-ancestor master HEAD` -- kod 0, na `04a161ef`
- `git show --remerge-diff 04a161ef` -- kod 0, tylko 4 usunięte linie znaczników w `.memlog.md`

**Bramka:** ta sesja nie uruchomiła bramki ani pełnych testów (polecenie Epic Leada). `04a161ef` nie ma wyniku bramki. Bramką jest wspólna bramka Epic Leada dla 1.3 i 1.4. Wyniki w tej sekcji wyżej dotyczą drzew sprzed tego merge.

## Auto Run Result

Status: built

Ticket 1.3 jest zbudowany i przechodzi bramkę, ran on ALDER (B760 Pro RS/D4).

**Zmiana.** Sonda `tools/probe-tiles.ps1` zbiera na UM760 fakty o oknach strony WWW i programu ze Sklepu i zapisuje jeden raport JSON bez danych osobowych. Uruchamia ją tylko użytkownik.

**Pliki:**
- `tools/probe-tiles.ps1` -- sonda: warunki, 8 kroków, sprzątanie, raport, self-test (55 przypadków).
- `tools/probe-tiles.mjs` -- pomocnik Node: jedna akcja CDP na uruchomienie.
- `tools/probe-tiles.test.mjs` -- 10 testów pomocnika na fałszywym serwerze CDP.
- `tools/fixtures/probe-tiles.html`, `tools/fixtures/probe-tiles.fixture.json` -- strona testowa i zmyślone dane self-testu.
- `tools/run-all-check-selftests.ps1` -- `probe-tiles` na liście self-testów.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- test tego wpisu.
- `tools/cdp.mjs` -- tylko komentarz o nowym użytkowniku trybu `account-manual`.
- `.../epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md` -- instrukcja po polsku.
- `architecture-mediastation.md` i `.memlog.md` -- AD-19, AD-20, AD-31 i drzewo źródeł.

**Przegląd (4 soczewki, 31 znalezisk: 10 medium, 17 low, 4 false, 0 high).**

Poprawki: 6 wpisów medium i 9 wpisów low.
- medium: PASS bez pomiaru; fałszywe `coversMonitor`; brak śladu okna, którego nie da się rozpoznać; `back` tracił stronę testową; obca strona brana za nową kartę; brak testu na `--manual`.
- low: powód braku odpowiedzi; czas `openMs`; pola pomocnika a fixture; instrukcja przerwania; przecinki; cztery luki w testach.

Odroczone: nic.

Odrzucone:
- Blind 3, Kalkulator w tle zostaje -- mało prawdopodobne; sonda i instrukcja każą zamknąć go ręcznie.
- Blind 5, wyjątek pomija dalsze pomiary -- tak mówi wiersz 6 macierzy.
- Blind 6, DIP a piksele -- fakty AD-31 nie porównują tych liczb.
- Blind 10, nazwa użytkownika równa słowu raportu -- mało prawdopodobne; wyjątki osłabiają ochronę.
- Edge 5, dwie strony bez odpowiedzi -- statyczne strony z dysku.
- Edge 6, okno powitalne bez AUMID -- okno UWP ma ramkę z AUMID.
- Edge 7, zły `-OutDir` -- głośny błąd przed startem czegokolwiek.
- Intencja 1, testy na atrapach -- punkty żywe należą do użytkownika.
- Intencja 4, zatrzymanie programu ze Sklepu -- intent-contract tego chce.
- Intencja 5, nowa karta i wpisy w architekturze -- plan ich wymaga.
- Intencja 6, `window.open` wstrzyknięte -- biegnie w stronie z gestem użytkownika.

**Zalecenie dalszego przeglądu: `true`.** Poprawki zmieniły reguły, które decydują o PASS (`noPage`, znacznik nowej strony, `back` tylko na `second`). Te reguły biegły tylko na atrapach. Nikt nie sprawdził ich na Edge z oknem, więc zły znacznik albo wolna nawigacja może dać FAIL przy działającej sondzie.

**Weryfikacja:** sekcja `## Verification`. Bramka na `c112013c`: `GATE PASS`, 2035 s. Punkty żywe: not-applicable, live checks off.

**Ryzyko, które zostaje:**
- Kolejność komend CDP, Kalkulator i odczyty Win32 na prawdziwym pulpicie sprawdzi dopiero bieg użytkownika na UM760.
- Pierwszy bieg testu Node mógł iść obok bramki innej sesji (DW-494); opis w Implementation Notes.

`bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

## Independent review

### 2026-12-24 — `bmad-review`, ran on ALDER (B760 Pro RS/D4)

Zakres: `git diff master...HEAD` do `e1700670`, bez planu. Plan był tylko wejściem `claims` dla soczewki edge-case-hunter. Soczewki: adversarial (14 znalezisk), edge-case-hunter (14), verification-gap (8). Soczewki structure i prose nie biegły, bo treść to kod.

Wynik: 36 znalezisk; 28 `patch`, 0 `defer`, 8 `reject`. Poprawki są w commicie `93580410`. Wiele znalezisk opisuje tę samą przyczynę, więc niżej są razem.

**Poprawki, reguły PASS (ryzyko z `## Auto Run Result`):**
- Adversarial 1, Edge 3: komenda CDP bez odpowiedzi (`cdp timeout`, `cdp closed`) dawała PASS bez pomiaru. Teraz pomocnik daje `noAnswer`, a krok ma FAIL. Odmowa od Edge zostaje faktem.
- Adversarial 2, Edge 1, Weryfikacja 4: czekanie kończyła każda zmiana listy celów. Karta, która jest na liście najpierw jako `about:blank`, dawała `opened: false` z PASS. Teraz każda akcja czeka do 5 s na swój wynik: stronę ze znacznikiem, pełny ekran albo brak strony.
- Adversarial 3, Edge 13: `openMs` był czasem pierwszej zmiany dowolnego celu. Teraz to czas, w którym strona kroku jest na liście.
- Edge 4, Weryfikacja 8: `edge` miał PASS bez strony `start` na liście. Teraz ta strona jest warunkiem.
- Weryfikacja 3: test bez odpowiedzi na `targets` nie sprawdzał linii `STEP`. Teraz sprawdza.

**Poprawki, program ze Sklepu:**
- Adversarial 8, Weryfikacja 5: sonda czytała ramkę, zanim było w niej okno `CoreWindow`. Teraz czeka na nie, do limitu 15 s; test ma wolny start programu.
- Adversarial 9, Edge 12: okno, które zniknęło przed odczytem, dawało FAIL bez powodu. Teraz jest pole `windowLost` i linia w konsoli.
- Edge 8: pid 0 z aktywacji pasował do każdego obcego okna bez `CoreWindow`. Teraz pid 0 nie pasuje do niczego.
- Weryfikacja 1: nowy test ramki bez `AppUserModel.ID`, czyli odpowiedzi, której AD-31 potrzebuje najbardziej.
- Weryfikacja 2: nowy test czyta `AppUserModel.ID` prawdziwą funkcją z prawdziwego okna, które nigdy się nie pokazuje.

**Poprawki, sprzątanie i warunki:**
- Adversarial 11, Edge 6: Edge zostawał na ekranie, gdy błąd albo Ctrl+C przyszły zaraz po starcie. Teraz sprzątanie szuka go po profilu.
- Edge 5: proces, który kończył się w czasie odczytu listy procesów, przerywał zatrzymanie Edge. Teraz sonda czyta czas startu wcześniej i pomija taki proces. Bez własnego testu: to wyścig.
- Edge 11: sonda czytała port, zanim plik był cały. Teraz wymaga dwóch linii, jak `cdp.mjs`.
- Adversarial 6: strony czytane po kolei mogły przekroczyć limit pomocnika. Teraz pomocnik czyta je równolegle. To zmienia odrzucenie Edge 5 z pierwszego przeglądu, bo poprawka jest mała.
- Adversarial 12: raport ma pole `machine.elevated`, bo konsola administratora może zmienić drzewo procesów Edge.
- Edge 9: zły albo pusty `-StoreApp` daje błąd od razu.
- Edge 10: klasa okna z identyfikatorem guid blokowała cały raport. Teraz trafia do niego tylko jej kształt.
- Adversarial 14: instrukcja mówi, że przy zajętym locku sonda czeka do 4 godzin i można ją przerwać.
- Weryfikacja 6 i 7: nowe testy `windowError`, `historyError` i limitu czasu pomocnika.

**Odrzucone:**
- Adversarial 4, `bounds` na nowej karcie daje PASS -- plan chce tej drogi (Design Notes, punkt 7), a raport ją nazywa: `page: new-tab`, `before: fullscreen`, `newWindow.opened: false`.
- Adversarial 5, `open-window` biegnie przy otwartej nowej karcie -- kolejność ustala plan, a `Page.bringToFront` jest spoza listy metod z intent-contract. Ryzyko zostaje niżej.
- Adversarial 7 i Edge 2, sygnatura listy może się zmienić z innego powodu -- po poprawce czekania sygnatura daje tylko pole `listChangedMs`, nie decyduje o kroku.
- Adversarial 10, otwarty program desktopowy z pakietu nie jest wykryty -- dotyczy tylko innego `-StoreApp`; Kalkulator ma ID na oknie; poprawka wymaga nowego wywołania Win32.
- Adversarial 13, `foreground` programu ze Sklepu może zależeć od blokady Windows -- AD-31 pyta o rozpoznanie okna, nie o pierwszy plan.
- Edge 7, Ctrl+C w czasie aktywacji zostawia program ze Sklepu -- okno czasu jest bardzo krótkie, a program zamyka się ręcznie.
- Edge 14, `node --version` i `ActivateApplication` nie mają limitu -- pierwsza komenda biegnie, zanim cokolwiek się otworzy; druga to synchroniczne wywołanie systemu, a limit wymaga osobnego procesu.

**Ryzyko, które zostaje:** wszystkie reguły dalej biegły tylko na atrapach. Prawdziwy Edge z oknem, Kalkulator i kolejność komend sprawdza dopiero użytkownik na UM760. Gdy raport ma `newWindow.opened: false`, sprawdź najpierw, czy strona `start` nie była w karcie w tle (Adversarial 5).

**Weryfikacja (ran on ALDER, drzewo commitu `93580410`, po ostatniej zmianie kodu, mutex bramki wolny przed startem):**

| Komenda | Kod | Ostatnia linia albo wynik | Czas |
| --- | --- | --- | --- |
| `node --test tools/probe-tiles.test.mjs tools/cdp.test.mjs` | 0 | 107 z 107, bez pominięć | 5 s |
| `powershell ... -File tools/probe-tiles.ps1 -SelfTest` | 0 | `SELFTEST PASS (69 cases)` | 11 s |
| `pwsh ... -File tools/probe-tiles.ps1 -SelfTest` | 0 | `SELFTEST PASS (69 cases)` | 9 s |
| `pwsh ... -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.` | 139 s |

- Pełna bramka: nie biegła po poprawkach z tego przeglądu. Decyzja Epic Leada, 2026-12-24 (auto): przegląd nie uruchamia bramki; dowodem po przeglądzie jest jedna bramka merge dla ticketów 1.3 i 1.4. `GATE PASS` na `c112013c` nie obejmuje commitu `93580410`.
- Self-test bramki: pominięty z tej samej decyzji. Bieg w 5.1 ruszył, ale został przerwany przed końcem, więc nie ma wyniku. Bieg w pwsh 7 nie ruszył.
- Punkty żywe: not-applicable, live checks off.
