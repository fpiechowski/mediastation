---
title: 'Sonda okien strony WWW i programu ze Sklepu, którą użytkownik uruchamia na UM760'
type: feature
ticket: '3'
created: '2026-12-24'
status: in-progress
baseline_revision: '8e7cc6cadfacfacb0f1926f800295bd10a440b52'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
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
- [ ] `tools/fixtures/probe-tiles.html` -- dodaj stronę bez zasobów z sieci, z krótkim tekstem i numerem dokumentu z `?p=` -- strona testowa z dysku.
- [ ] `tools/probe-tiles.mjs` i `tools/probe-tiles.test.mjs` -- zbuduj pomocnika według „Pomocnik Node” i testy wierszy 14–16 na fałszywym serwerze -- jedyna droga do CDP.
- [ ] `tools/fixtures/probe-tiles.fixture.json` -- dodaj okna, odpowiedzi pomocnika i program ze Sklepu dla całego przebiegu -- „zapisane dane” self-testu.
- [ ] `tools/probe-tiles.ps1` -- zbuduj cienki przebieg przez wszystkie warstwy: parametry, `$Steps`, odmowa, tabela `$Io`, 8 kroków, raport, `-SelfTest` na fixture -- tracer bullet.
- [ ] `tools/probe-tiles.ps1` -- dodaj warunki, sprzątanie, szukanie przecieków, prawdziwe odczyty Win32 i przypadek `CASE` dla każdego wiersza 1–13, także prawdziwe funkcje na procesach bez okna -- przegląd 1.2 znalazł żywy kod bez testu.
- [ ] `tools/run-all-check-selftests.ps1` -- dopisz `probe-tiles` na końcu listy i popraw opis -- self-test wchodzi do bramki.
- [ ] `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- dodaj test, że `-List` zawiera `probe-tiles` -- usunięcie wpisu daje czerwony test.
- [ ] `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md` -- napisz instrukcję według „Instrukcja” -- E01-REQ-16.
- [ ] `tools/cdp.mjs`, `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` obok niego -- zapisz zbudowaną sondę: komentarz `:11-12` i AD-19 wymieniają `probe-tiles.mjs` jako użytkownika trybu `account-manual`; AD-20 `:1185` ma czwarty plik z nazwy; AD-31 „Sonda kafelków” i drzewo źródeł mają `[zbudowane, ticket 1.3, <data> (auto)]`; wpis `event` w `.memlog.md`. Znacznik w nagłówku AD-31 i oba `[ZAŁOŻENIE ...]` zostają -- decyzja epiki o AD budowanym w części.

**Acceptance Criteria:**
- E01-REQ-16: WHEN `tools/run-all-check-selftests.ps1` biegnie, the skrypt shall wypisać `PASS probe-tiles [5.1]` i `PASS probe-tiles [7]`.
- E01-REQ-16: The self-test shall nie uruchamiać Edge ani programu ze Sklepu, nie używać sieci poza 127.0.0.1 i nie czytać `%LOCALAPPDATA%\MediaStation`.
- E01-REQ-16: The źródło sondy shall nie zawierać odczytu tytułu okna, `openServiceProfile` ani ścieżki `profiles\`; pilnuje tego przypadek AST self-testu, także na próbce z zakazanym użyciem.
- E01-REQ-16: WHEN użytkownik czyta `sonda-kafelkow-um760.md`, the instrukcja shall podać kolejno: warunki, zamknięcie MediaStation, komendę, co widać na ekranie, miejsce raportu, co oddać i powrót do MediaStation.
- INV-8: The gałąź shall nie zmieniać plików z listy **Never** (`git diff --stat <baseline>`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual` na UM760: 8 linii `STEP ... PASS`, kod 0, raport bez danych osobowych, po biegu nie ma okna sondy ani folderu `%TEMP%\probe-tiles-*`. Uruchamia tylko użytkownik.

**Manual checks (if no CLI):**
- Instrukcja: przeczytaj ją obok kodu. Każda komenda, linia skryptu i powód brzmi w obu tak samo.

## Auto Run Result

Status: ready-for-dev

Plan jest gotowy, ran on ALDER (B760 Pro RS/D4). Bieg zatrzymał się po planowaniu, zgodnie z poleceniem.

- Pytanie o AD-19 jest rozstrzygnięte: pasuje tryb `account-manual` (Design Notes, punkt 1).
- Ryzyko podniesione z `low` na `medium` (Design Notes, punkt 2).
- Testy: żaden pełny bieg w tym etapie. Etap planu nie zmienia kodu.
- Ryzyko, które zostaje: żaden bieg agenta nie sprawdzi kolejności komend CDP na prawdziwym Edge z oknem. Dlatego błąd jednej komendy nie zatrzymuje sondy, tylko trafia do raportu.
- `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.
