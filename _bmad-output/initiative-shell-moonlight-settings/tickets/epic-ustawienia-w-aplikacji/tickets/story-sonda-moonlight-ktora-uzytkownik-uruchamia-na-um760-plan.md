---
title: 'Sonda Moonlight, którą użytkownik uruchamia na UM760'
type: feature
ticket: '2'
created: '2026-12-24'
status: built
baseline_revision: 'c0b76f45e1517e93521f8a725c403da69f35044f'
route: full
route_source: pinned
risk: medium
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

**Problem:** AD-29 i AD-30 stoją na założeniach o prawdziwym kliencie Moonlight: format magazynu, CSV, uuid jako argument, kod wyjścia, zgłoszenie #2039. Sesje agentów nie uruchamiają Moonlight, więc nikt tych założeń nie sprawdził.

**Approach:** Skrypt `tools/probe-moonlight.ps1` zbiera te fakty na UM760, gdy uruchomi go użytkownik, i zapisuje jeden raport JSON bez danych osobowych. Self-test sprawdza cały przebieg na zapisanych danych. Instrukcja po polsku prowadzi użytkownika krok po kroku.

## Boundaries & Constraints

**Always:**
- INV-8: każde dziecko inicjatywy spełnia linie Constraints specu MVP, których inicjatywa nie zmienia.
- Sonda nie zapisuje niczego w danych Moonlight i nie paruje. Klienta woła tylko z `list` i `stream`.
- Sonda nie czyta danych wartości `key`, `certificate` i `uniqueid` z korzenia magazynu. Zapisuje tylko ich nazwę i typ.
- Raport powstaje z pól dozwolonych. Tekst z klienta albo hosta, którego sonda nie zna, trafia do raportu tylko jako kod albo kształt.
- Konsola może pokazać nazwę komputera i gry, bo użytkownik musi wybrać. Raport nie może.
- Sonda zatrzymuje tylko procesy, które sama uruchomiła.
- Skrypt działa w Windows PowerShell 5.1 i pwsh 7, a plik ma tylko znaki ASCII. Kod, komentarze i wyjście skryptu są po angielsku, instrukcja jest po polsku.
- Agent uruchamia tylko `-SelfTest`.

**Never:**
- Zmiana `tools/probe-moonlight-quit.ps1`, `tools/MediaStation.Checks.psm1` i plików `tools/check-*`.
- Komendy `quit` i `pair`, zapytanie HTTPS, użycie klucza klienta (spike w epic-hosty-moonlight).
- Czytnik magazynu albo parser CSV w `src/` i fixture z prawdziwego raportu (epic-hosty-moonlight).
- `tools/probe-tiles.ps1` i jego wpis na liście (ticket 1.3).
- Pozycja w `tools/coverage-map.json` i krok bramki: sonda nie jest checkiem.

## I/O & Edge-Case Matrix

Każdy wiersz to przypadek `-SelfTest`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-16 | Cały przebieg | fixture: jeden host, 4 gry, 5 startów | raport ma wszystkie części, 6 linii `STEP ... PASS`, kod 0 | — |
| E01-REQ-16 | Dane osobowe | w fixture: nazwa komputera i użytkownika, IPv4, IPv6, MAC, uuid, PEM, nazwy gier, ścieżka okładki z `C:\Users\<imię>` | w tekście raportu nie ma żadnej z tych wartości, są znaczniki; ta sama wartość ma zawsze ten sam znacznik | — |
| E01-REQ-16 | Przeciek mimo znaczników | raport z podstawioną wartością osobową | plik raportu nie powstaje, linia `PROBLEM leak at <ścieżka JSON>` bez wartości, kod 1 | — |
| E01-REQ-16 | Wersja podobna do IPv4 | `appversion` `7.1.431.-1`, `FileVersion` `6.2.0.0` | wartość zostaje w raporcie | — |
| E01-REQ-16 | Klucz klienta | magazyn ma `key`, `certificate`, `uniqueid` | raport ma ich nazwę i typ; czytnik nie dostał żadnej prośby o ich dane | prośba o dane rzuca wyjątek |
| E01-REQ-16 | Bramka | proces potomny bez `-Manual` i bez `MS_FOREGROUND_LOCK_OWNER` | 6 linii `STEP <krok> COULD-NOT-RUN not-under-runner`, linia `VERDICT`, kod 2, brak raportu | — |
| E01-REQ-16 | uuid nieprzyjęty | `list <uuid>` kończy się kodem różnym od 0 | `uuidAccepted: false`, krok `list-uuid` to PASS (fakt zmierzony), `stream` dostaje nazwę | — |
| E01-REQ-16 | `list` po nazwie zawodzi | kod 1 albo -1 | do 3 prób, każda w raporcie; po trzeciej krok FAIL, a sonda pyta o nazwę gry | — |
| E01-REQ-16 | Trudny CSV | nazwa z cudzysłowem, przecinkiem, polską literą i niewidocznym znakiem; wiersz bez formatu; id `114514` | kształt nazwy w raporcie, zły wiersz jako `<unparsed-row>`, `114514` bez zmian | — |
| E01-REQ-16 | Start bez okna streamu (#2039) | okna `SDL_app` nie ma 45 s | `windowSeen: false`, prośba o zamknięcie komunikatu, potem kod wyjścia | — |
| E01-REQ-16 | Klient nie kończy się | 10 min od startu | sonda zamyka własny proces, `stoppedByProbe: true`, `exitCode: null` | — |
| E01-REQ-16 | Przerwanie serii | użytkownik wpisał `q` po 2 startach | raport z 2 startami, krok `starts` FAIL, kod 1 | — |
| E01-REQ-16 | Kod wyjścia prawdziwego procesu | `cmd.exe /c exit 3` i `exit -1` przez funkcję startu sondy | 3 i -1 w obu edycjach; dziecko nie ma `__COMPAT_LAYER` | — |
| E01-REQ-16 | Brak warunków | brak klienta, host nie odpowiada, MediaStation albo Moonlight działa, zajęty lock | powód na konsoli, linie `STEP` z powodem, kod 2, brak raportu | — |

</intent-contract>

## Code Map

- `tools/probe-moonlight.ps1` -- nowy plik.
- `tools/fixtures/probe-moonlight.fixture.json` -- nowe, w całości zmyślone dane self-testu. Znaki spoza ASCII jako `\u`. PEM to jawna atrapa.
- `tools/run-all-check-selftests.ps1:3-13`, `:77-78`, `:96` -- lista `$script:NamedSelfTestFiles` i opis, który nazywa jej pliki.
- `tools/MediaStation.Checks.psm1` -- tylko użycie:
  - `Test-UnderRunner` `:2318` (linie `STEP` i `VERDICT` odmowy; woła się zaraz po `$Steps`), `Get-StopReason` `:2100`, `Write-UnfinishedSteps` `:2150`, `Write-StepResult` `:2056`;
  - `Wait-ForegroundLock` `:401` (zwraca powód, nie kończy skryptu), `Set-CheckContext` `:107`, `Set-ChecksPSModulePath` `:322`;
  - `Start-CheckChildProcess` `:1512` (usuwa `__COMPAT_LAYER`, DW-476; łączy argumenty spacją bez cudzysłowów, więc sonda cytuje je sama), `Get-MoonlightClientPath` `:1031`, `Test-TcpPort` `:1888`;
  - `Write-CaseResult` `:2357`, `Invoke-RunCleanup` `:2281`.
- `tools/probe-moonlight-quit.ps1:118-145`, `:215-232` -- wzór `EnumWindows` i czekania na okno `SDL_app`; tylko odczyt.
- `tools/register-drift-probe-task.ps1:572-577`, `:1173-1190` -- wzór self-testu: licznik, ledger, `selftest-did-not-crash`, `SELFTEST PASS|FAIL`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:230-236` -- argumenty `stream` produktu; sonda używa tych samych. `:245-252`: folder roboczy to folder klienta, a dziecko nie ma zmiennych `MEDIASTATION_*`.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:145` -- `ListChecksWithSelfTest` pyta skrypt self-testów o `-List`; tu dochodzi strażnik listy.
- `tools/run-gates.ps1:955` -- inwentarz czyta linie `CASE` tylko z plików `check-*`. Porażkę sondy bramka widzi więc tylko po kodzie wyjścia: self-test musi kończyć się kodem 1.
- `_bmad-output/research-shell-moonlight-settings/digests/A1-moonlight-client-r1-1.md` -- fakty ze źródeł klienta: kody `list` (0, 1, -1), nagłówek CSV, wada cudzysłowu w 6.2.0, klucze magazynu, `portable.dat`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1185` (AD-20), `:1711-1714` (AD-29), `:1962` (drzewo źródeł), `:1904-1909` (reguła „Zmiana AD w budowie”) i `.memlog.md` obok.

## Tasks & Acceptance

**Execution:**
- [x] `tools/fixtures/probe-moonlight.fixture.json` -- dodaj drzewo magazynu, bajty odpowiedzi `list`, `serverinfo` Vibepollo i Sunshine, zasób wersji i 5 startów -- „zapisane dane” self-testu.
- [x] `tools/probe-moonlight.ps1` -- zbuduj cienki przebieg przez wszystkie warstwy: parametry, `$Steps`, odmowa, części raportu przez wymienne funkcje (magazyn, wersja, HTTP, proces, okna, pytania), zapis raportu, `-SelfTest` na fixture -- tracer bullet.
- [x] `tools/probe-moonlight.ps1` -- dodaj znaczniki, końcowe szukanie przecieków, parser CSV, 5 startów, warunki i sprzątanie, a dla każdego wiersza macierzy przypadek `CASE` -- wymagania ticketu.
- [x] `tools/run-all-check-selftests.ps1` -- dopisz `probe-moonlight` na końcu listy i popraw opis -- self-test wchodzi do bramki.
- [x] `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- dodaj test, że `-List` zawiera `probe-moonlight` -- usunięcie wpisu daje czerwony test, a `tools/check-*` zostają bez zmian.
- [x] `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md` -- napisz instrukcję według „Instrukcja” w Design Notes -- E01-REQ-16.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md` -- zapisz zbudowaną sondę: AD-29, „Pierwszy bilet”, punkt 1: znacznik `[zbudowane, ticket 1.2, <data> (auto)]`, 5 startów robi sonda komendą `stream`, raport ma też okna i czasy. AD-20 `:1185`: trzeci plik z nazwy. `:1962`: `[do zbudowania]` na `[zbudowane, ticket 1.2]`. Wpis `event` w `.memlog.md`. Znacznik w nagłówku AD-29 i `[ZAŁOŻENIE ...]` zostają -- decyzja epiki o AD budowanym w części.

**Acceptance Criteria:**
- E01-REQ-16: WHEN `tools/run-all-check-selftests.ps1` biegnie, the skrypt shall wypisać `PASS probe-moonlight [5.1]` i `PASS probe-moonlight [7]`.
- E01-REQ-16: The self-test shall nie uruchamiać Moonlight, nie używać sieci i nie czytać `HKCU` ani `%LOCALAPPDATA%\MediaStation`.
- E01-REQ-16: The źródło sondy shall nie zawierać komendy zapisu do rejestru ani argumentu klienta innego niż `list` i `stream`; pilnuje tego przypadek AST self-testu, także na próbce z zakazaną komendą.
- E01-REQ-16: WHEN użytkownik czyta `sonda-moonlight-um760.md`, the instrukcja shall podać kolejno: warunki, zamknięcie MediaStation, komendę, każde pytanie skryptu, pięć startów, miejsce raportu, co oddać i powrót do MediaStation.
- INV-8: The gałąź shall nie zmieniać plików z listy **Never** (`git diff --stat <baseline>`).

## Implementation Notes

- Ran on ALDER (B760 Pro RS/D4). Implementacja w tej sesji, bez subagenta implementacji. Agent nie uruchomił sondy, Moonlight, MediaStation ani Edge z oknem. Uruchomił tylko `-SelfTest` i bramkę.
- Fixture ma klucz `(root)` zamiast pustej nazwy, bo `ConvertFrom-Json` nie przyjmuje pustej nazwy właściwości.
- Ścieżki klienta łączy `[System.IO.Path]::Combine`, bo `Join-Path` żąda istniejącego dysku, a self-test ma klienta na dysku `X:`.
- Po przeglądzie raport ma dodatkowo `steps`, `serverinfo.statusCode` i `error` (typ wyjątku i linia, tylko po błędzie).
- Self-test ma 59 przypadków. Przypadki `live-*` uruchamiają prawdziwe funkcje na `wscript.exe` bez okna i na plikach w folderze tymczasowym.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 43 findings — high 0, medium 4, low 33, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` Raport nie tłumaczy porażki — dodane `steps` i `error` (typ i linia); rewizji skryptu nie dodaję, bo skrypt może biec bez gita.
  - `[low]` `[patch]` Ctrl+C gubi fakty — instrukcja mówi, żeby przerywać przez `q`, które zapisuje raport.
  - `[low]` `[reject]` Jeden przeciek odrzuca cały raport, także fałszywy — macierz żąda braku pliku; `PROBLEM leak at <ścieżka>` mówi, co poprawić, a kolizja wymaga nazwy osobowej równej słowu technicznemu.
  - `[low]` `[patch]` `uuidAccepted: false` także wtedy, gdy lista po nazwie nie działa — teraz `null`.
  - `[low]` `[patch]` `list-name` PASS bez czytelnego CSV — PASS wymaga nagłówka.
  - `[low]` `[patch]` `serverinfo` PASS przy `status_code` innym niż 200 — raport ma `statusCode`, PASS wymaga 200.
  - `[low]` `[patch]` Dekodowanie `ansi` brało stronę kodową formatu regionalnego — bierze stronę kodową systemu.
  - `[low]` `[reject]` Sonda próbuje tylko jednego adresu hosta — plan tak stanowi (lokalny, potem ręczny, gdy lokalny pusty); martwy adres kończy bieg kodem 2 bez skutków, a drugi adres to nowa gałąź.
  - `[low]` `[patch]` Zły `-Game` szedł do startów — sonda ostrzega i pyta o grę z listy.
  - `[low]` `[patch]` Zapytania w pętli okna przesuwają czasy — drzewo procesów odświeża się co 2 s, nie co 0,5 s.
  - `[medium]` `[patch]` Żywe `Start`, `Exited`, `ExitCode`, `Window`, `Stop` bez testu — przypadki `live-*` na `wscript.exe` bez okna.
  - `[low]` `[reject]` Nic nie trzyma argumentów `stream` równych produktowi — sonda to jednorazowy pomiar, self-test przypina argumenty literałem.
  - `[low]` `[patch]` Instrukcja nie żądała, żeby na hoście nie działała gra — dodany warunek.
  - `[low]` `[patch]` Tabela kodów nie miała `VERDICT no report.` — dodane.
  - `[false]` `[reject]` Plan nie ma dowodów dev — Finalize je zapisuje; to finding o pliku planu, nie o kodzie.
  - `[low]` `[patch]` AD-20 mówi o 27 checkach w czasie teraźniejszym — zdanie mówi, że to liczba z bramki 7.8.
  - `[low]` `[reject]` Jedyny host bez `hostname` albo adresu — Moonlight zapisuje nazwę; brak adresu kończy bieg kodem 2 bez skutków.
  - `[low]` `[reject]` Wpisany host z portem traktowany jak IPv6 — pytanie pada tylko przy pustym magazynie i prosi o nazwę albo adres; skutek to kod 2.
  - `[low]` `[patch]` `serverinfo` z błędnym `status_code` — jak wyżej, PASS wymaga 200.
  - `[low]` `[patch]` `currentGameDuring` po zniknięciu okna — próbka tylko przy widocznym oknie.
  - `[low]` `[patch]` Po zamknięciu okna klient stoi na komunikacie, sonda milczy — instrukcja każe zamknąć okno.
  - `[low]` `[patch]` `-Game` bez dopasowania — jak wyżej.
  - `[low]` `[reject]` Znana wartość równa słowu raportu daje fałszywy przeciek — jak w trzecim wierszu.
  - `[low]` `[reject]` MediaStation albo lock mogą wystartować w czasie pytań — MediaStation startuje przy logowaniu, a żywy bieg i sondę prowadzi ta sama osoba.
  - `[low]` `[patch]` Folder raportu bez prawa zapisu kończył skrypt bez `STEP` i `VERDICT` — `PROBLEM` i `VERDICT no report.`.
  - `[low]` `[reject]` Self-test czyta `HKCU` przez `Set-ChecksPSModulePath` — czyta tylko zmienną `PSModulePath` użytkownika, przez wspólny moduł, który plan wskazuje; danych Moonlight nie czyta.
  - `[medium]` `[patch]` Warunki, `Identity`, `Client` i główna ścieżka `-Manual` bez testu — przypadki `live-identity-and-machine` i `live-client-and-lock`; blok główny z `-Manual` zostaje bez testu, bo agent nie uruchamia sondy.
  - `[medium]` `[patch]` Prawdziwy start streamu bez testu — `live-start-reads-the-exit-code`, `live-start-stops-its-process`.
  - `[low]` `[patch]` HTTP `serverinfo` bez testu — `serverinfo-address-in-the-url`; samo żądanie zostaje bez testu, bo self-test nie używa sieci.
  - `[low]` `[patch]` Adres i port dla `serverinfo` niewidoczne w teście — `serverinfo-asks-the-manual-address-and-port`.
  - `[low]` `[patch]` Wybór hosta, `-MoonlightHost`, `-Game` bez testu — trzy przypadki.
  - `[low]` `[patch]` Limit `list` i FAIL `list-uuid` bez testu — dwa przypadki.
  - `[low]` `[patch]` Zatrzymanie drzewa tylko bez dzieci — `live-stop-ends-the-child-too`.
  - `[low]` `[patch]` Raport częściowy po błędzie bez testu — `failure-in-the-middle-keeps-the-facts`.
  - `[low]` `[patch]` Reguła dwóch odczytów bez testu — `one-hidden-read-does-not-end-the-window`.
  - `[medium]` `[patch]` Żywy kod nie ma testu (audyt intencji) — ta sama przyczyna co przypadki `live-*`.
  - `[low]` `[reject]` Dowód „tylko czyta” to AST, komendy i atrapa — tak żąda kryterium planu; prawdziwy klient biegnie tylko u użytkownika.
  - `[false]` `[reject]` Brak raportu przy niespełnionych warunkach albo przecieku — macierz planu tego żąda.
  - `[false]` `[reject]` `starts` PASS przy `exitCode` null albo `neverAppeared` — decyzja 2: PASS znaczy „fakt zmierzony”.
  - `[false]` `[reject]` `list-uuid` PASS znaczy tylko brak przekroczenia czasu — decyzja 2.
  - `[false]` `[reject]` Jeden argument hosta na wszystkie starty — decyzja 9: uuid, gdy `list` go przyjął, jak produkt.
  - `[low]` `[reject]` Klient przenośny ma magazyn poza rejestrem — raport niesie `portable: true`; UM760 ma klienta z instalatora, a czytanie pliku ini to nowa funkcja.
  - `[false]` `[reject]` Fixture trzyma przekształcony CSV, nie surowe bajty — decyzja 5 zabrania nazw w raporcie, więc surowych bajtów nie może być.

## Design Notes

**Decyzje (auto), 2026-12-24, plan 1.2, ran on ALDER (B760 Pro RS/D4):**

1. **Ryzyko `medium`, a nie `low`:** repo jest dziś publiczne, a raport ma do niego trafić jako fixture. Przeciek byłby trwały.
2. **Kroki:** `$Steps = @('version', 'store', 'serverinfo', 'list-name', 'list-uuid', 'starts')`. PASS znaczy „fakt zmierzony”, a nie „fakt zgodny z założeniem”. Kod 0: wszystkie PASS. Kod 1: krok FAIL albo przeciek. Kod 2: sonda nie mogła biec.
3. **Parametry:** `-Manual`, `-SelfTest`, `-MoonlightExe`, `-MoonlightHost`, `-Game`, `-OutDir`, `-LockWaitMinutes` (240). Bez `-MoonlightHost` sonda bierze jedyny host z magazynu albo pokazuje listę z numerami. Tak samo wybiera grę.
4. **Dwie warstwy ochrony danych.** Pierwsza: raport powstaje tylko z pól dozwolonych. Druga: przed zapisem sonda przegląda każdą wartość tekstową raportu, szuka znanych wartości osobowych (bez wielkości liter, całe słowa) i wzorców (PEM, uuid, IPv4, IPv6, MAC, 32 i więcej znaków hex, `\Users\`). Wzorca IPv4 nie stosuje do pól wersji, które pasują do `^\d+(\.-?\d+){1,3}$`. Raport powstaje w pamięci, więc przeciek nie zostawia pliku.
5. **Znaczniki:** `<host-1>`, `<address-1>`, `<uuid-1>`, `<mac-1>`, `<cert-1>`, `<game-1>`, `<user>`. Id gry to kolejna liczba od 1001, żeby CSV dalej dał się czytać; `0` i `114514` zostają. Nazwa gry to dana domowa (tabela konwencji architektury), więc raport ma tylko jej kształt: długość, cudzysłowy, znaki spoza ASCII i kody znaków niewidocznych.
6. **Magazyn:** odczyt przez `OpenSubKey` bez prawa zapisu. Typ daje `GetValueKind`, które nie zwraca danych. Dane wolno czytać tylko z `hosts\<n>` (nazwy, uuid, `mac`, adresy, porty, `srvcert`). Dla nich raport ma też kodowanie (`plain`, `byteArrayText`, `binary`, `empty`), bo parser epic-hosty-moonlight go potrzebuje. Segment z samych cyfr zmienia się w `#`, a wpisy się sumują, więc setka gier to kilka linii. `portable.dat` w folderze klienta daje `portable: true`.
7. **`list`:** wyjście idzie do pliku w folderze tymczasowym, który sonda usuwa w sprzątaniu. Sonda czyta bajty i zapisuje kodowanie (`ascii`, `utf-8`, `ansi`), bo klient może pisać w stronie kodowej systemu. Limit to 45 s: klient sam czeka 30 s, a sonda ma zobaczyć jego kod. Stderr trafia do raportu tylko jako klasa (`none`, `connectFailed`, `notPaired`, `other`).
8. **`serverinfo`:** tylko HTTP, adres lokalny albo ręczny, port z magazynu (zapas 47989), termin 2 s, bez proxy. Raport ma nazwy wszystkich pól, a wartości tylko pól technicznych: `appversion`, `GfeVersion`, `HttpsPort`, `ExternalPort`, `MaxLumaPixelsHEVC`, `ServerCodecModeSupport`, `PairStatus`, `currentgame`, `state`. Sonda pyta przed startami, w trakcie każdego streamu i po nim: tak sprawdza zdanie AD-29, że Vibepollo po HTTP zawsze podaje 0.
9. **Pięć startów:** sonda uruchamia `stream <host> <gra> --display-mode borderless --mute-on-focus-loss`, jak produkt, z uuid, gdy `list` go przyjął. Końce: 1 rozłącz, 2 rozłącz, 3 zakończ grę w grze, 4 rozłącz, 5 zakończ grę w grze. Starty 1 i 4 są więc świeże, starty 2, 3 i 5 to powrót do gry, a po ostatnim gra na hoście nie działa. Po każdym starcie sonda pyta, co się stało, i zapisuje odpowiedź obok kodu, bo kod bez niej nic nie mówi. Raport ma też czas pojawienia się i zniknięcia okna `SDL_app` i czas końca procesu: AD-30 potrzebuje ich do progu 3 s.
10. **Kod wyjścia w 5.1:** sonda czyta `.Handle` zaraz po starcie, inaczej `ExitCode` jest pusty.
11. **MediaStation musi być zamknięta**, jak w `probe-moonlight-quit.ps1`: jej okno i hook wejścia zmieniłyby wynik. Powody w liniach `STEP`: brak klienta `no-hardware:moonlight-client`, host nie odpowiada `no-hardware:moonlight-host` (oba `NOT-APPLICABLE`), działa MediaStation albo Moonlight `busy`, zajęty lock `lock` (oba `COULD-NOT-RUN`). Tekst o działającym procesie nie stoi w tabeli `Get-StopReason`, więc sonda podaje `busy` wprost do `Write-UnfinishedSteps`.
12. **Własny mały typ `EnumWindows`** zamiast wspólnego: wspólny wymaga zmiany modułu i starej sondy, a obie są poza ticketem.

Raport (`%LOCALAPPDATA%\MediaStation\logs\moonlight-probe-<data>\moonlight-probe-report.json`, UTF-8 bez BOM), skrót:

```json
{ "schemaVersion": 1, "machine": { "board": "F7BSI", "model": "EliteMini Series", "windows": "10.0.26300" },
  "client": { "pathKind": "default", "portable": false, "version": { "ProductName": "Moonlight", "FileVersion": "6.2.0.0" } },
  "store": { "hostCount": 1, "entries": [ { "path": "hosts\\#", "name": "srvcert", "kinds": ["String"], "encoding": ["byteArrayText"], "count": 1 } ] },
  "list": { "byName": [ { "exitCode": 0, "seconds": 1.4, "encoding": "utf-8", "stderr": "none", "csv": ["Name, ID, ...", "\"<game-1>\",1001,false,..."] } ], "uuidAccepted": true },
  "starts": [ { "n": 1, "hostArgument": "uuid", "ending": "disconnect", "userSaid": "disconnected", "windowSeen": true, "windowGoneMs": 61200, "exitedMs": 61900, "exitCode": 0, "stoppedByProbe": false } ] }
```

**Instrukcja** (po polsku, krótkie kroki, komendy do skopiowania, pytania skryptu cytowane po angielsku z wyjaśnieniem):
- Warunki: host Vibepollo włączony i sparowany, klawiatura przy UM760, ok. 10 min, zwykła konsola (nie administrator). Potrzebne są tylko `tools/probe-moonlight.ps1` i `tools/MediaStation.Checks.psm1` w jednym folderze: z repo na UM760 albo skopiowane.
- Zamknięcie: `Stop-ScheduledTask -TaskName MediaStation`, potem `taskkill /IM MediaStation.exe`; gdy proces zostaje, `Stop-Process -Name MediaStation`. Zamknij też okno Moonlight.
- Start: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual`.
- Pięć startów w tabeli: co zrobić i co odpowiedzieć. Rozłączenie to Ctrl+Alt+Shift+Q. Gdy gra się nie pokaże, zamknij komunikat i odpowiedz, że gry nie było: to ważny wynik (#2039).
- Oddanie: tylko plik `moonlight-probe-report.json`. Nie oddawaj tekstu konsoli, bo ma nazwy. Przejrzyj plik przed oddaniem.
- Powrót: `Start-ScheduledTask -TaskName MediaStation`. Na końcu tabela kodów 0, 1 i 2 z tym, co zrobić.

## Verification

**Commands (dev zapisuje każdą z kodem wyjścia i commitem):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS`, bez `CASE FAIL`
- `pwsh -NoProfile -File tools/probe-moonlight.ps1 -SelfTest` -- expected: to samo; każda edycja poniżej 30 s, bo krok `selftests` ma mało zapasu (DW-535)
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- expected: kod 0, ostatnia linia `probe-moonlight`
- `uv run _bmad/method/scripts/tickets.py --project-root . status` -- expected: plik instrukcji w folderze epiki nie daje nowego wpisu w `problems`
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.2` -- expected: `GATE PASS`, w `selftests.log` linie `PASS probe-moonlight [5.1]` i `[7]`; raz, w tle, limit 60 min. Bramka zawiera `dotnet test` z filtrem `Category!=Desktop` i `check-checks-module.ps1 -NoDesktop`, więc nie uruchamiaj ich osobno.

Czerwony `selftests` tylko z powodu limitu 25 min to DW-535. Poprawka (backlog-61, limit 30 min) nie jest na bazie `78a91736`, więc najpierw sprawdź, czy `master` już ją ma.

**Live (not-applicable: live checks off):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual` na UM760 z włączonym hostem: 6 linii `STEP ... PASS`, kod 0, raport bez danych osobowych. Uruchamia tylko użytkownik.

**Manual checks (if no CLI):**
- Instrukcja: przeczytaj ją obok kodu. Każde pytanie skryptu i każda komenda brzmi w obu tak samo.

### Merge of master 2026-12-24

Ran on ALDER (B760 Pro RS/D4).

- Commit merge: `fe110b09`. Rodzice: `db88160c` (gałąź) i `362844b7` (`master`).
- Przed tym merge HEAD gałęzi to `db88160c`, nie `076ba958` z briefu. `db88160c` to wcześniejszy merge `master` (`b2788bcb`) z 2026-12-24 05:15.
- Konflikt w jednym pliku: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md`. Zostały obie strony, w kolejności czasu: najpierw wpis gałęzi (sonda Moonlight, 04:25), potem cztery wpisy z `master` (05:50). Usunięte są tylko cztery linie znaczników. Końce linii CRLF zostały. Wynik to `HEAD` plus 4 linie i `master` plus 1 linia.
- `architecture-mediastation.md` scalił się bez konfliktu. Względem `master` różni się tylko zmianami gałęzi (AD-20, AD-29, drzewo plików).
- `deferred-work.md` jest taki sam jak w `master`. Gałąź nie ma w nim własnych wpisów.
- Przegląd (`bmad-review`) nie biegł: lista konfliktów zawiera tylko plik w `_bmad-output/`.
- Pełna bramka, `dotnet test` i `npm test` nie biegły (polecenie Epic Leada). Bramkę merge uruchamia Epic Lead.

Komendy przed commitem merge (HEAD `db88160c`, MERGE_HEAD `362844b7`):

- `git merge --no-edit master` -- kod 1, jeden konflikt.
- `git diff --name-only --diff-filter=U` -- kod 0. Po merge: `.memlog.md`. Po rozwiązaniu: pusto.
- `git diff --check` -- kod 0, pusto.
- `git diff --cached --check HEAD -- <.memlog.md>` -- kod 0, pusto.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)( |$)" -- <.memlog.md>` -- kod 1, brak trafień.
- `git grep -n -E "^[|]{7}( |$)" -- <.memlog.md>` -- kod 1, brak trafień.
- `git commit --no-edit` -- kod 0, commit `fe110b09`.

Szybkie sprawdzenia na `fe110b09`:

- `pwsh -NoProfile -File tools/probe-moonlight.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (59 cases)`, 10 s.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (59 cases)`, 14 s.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- kod 0, ostatnia linia `probe-moonlight`.
- `uv run _bmad/method/scripts/tickets.py --project-root . status` -- kod 0, bez pola `problems`.

## Auto Run Result

Status: built

**Zmiana:** `tools/probe-moonlight.ps1` zbiera na UM760 fakty o kliencie Moonlight i zapisuje jeden raport JSON bez danych osobowych. Self-test sprawdza przebieg na zapisanych danych. Instrukcja po polsku prowadzi użytkownika. Ran on ALDER (B760 Pro RS/D4). `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

**Pliki:**
- `tools/probe-moonlight.ps1` — sonda i jej `-SelfTest` (nowy).
- `tools/fixtures/probe-moonlight.fixture.json` — zmyślone dane magazynu, `list`, `serverinfo` i startów (nowy).
- `tools/run-all-check-selftests.ps1` — `probe-moonlight` na liście self-testów.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` — test, że `-List` zawiera `probe-moonlight`.
- `.../epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md` — instrukcja dla użytkownika (nowy).
- `.../architecture-mediastation/architecture-mediastation.md` i `.memlog.md` — AD-20, AD-29 i drzewo plików: znaczniki `[zbudowane, ticket 1.2]`.

**Przegląd** (`thorough`: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 43 findings. Poprawione 27 wierszy (medium 4, low 23). Cztery wiersze medium mają jedną przyczynę: żywy kod sondy nie miał testu. Odłożone: 0. Odrzucone 16:
- fałszywy przeciek odrzuca cały raport (2 wiersze) — macierz żąda braku pliku;
- jeden adres hosta — plan tak stanowi;
- brak testu zgodności argumentów `stream` z produktem — sonda to jednorazowy pomiar;
- host bez nazwy lub adresu, wpisany host z portem — skutkiem jest kod 2 bez zmian na maszynie;
- MediaStation albo lock startują w czasie pytań — nie w normalnym użyciu;
- odczyt `PSModulePath` w self-teście — wspólny moduł, bez danych Moonlight;
- dowód „tylko czyta” przez AST i atrapę — tak żąda kryterium;
- klient przenośny — raport niesie `portable: true`;
- `false` (6): dowody dev w planie (zapisuje je Finalize), brak raportu przy warunkach lub przecieku (macierz), `starts` i `list-uuid` PASS (decyzja 2), jeden argument hosta (decyzja 9), przekształcony CSV w fixture (decyzja 5).

**Follow-up review:** `false`. Jedna grupa `medium` poprawiona, żadna `high`.

**Weryfikacja** (commit 37bd290a, po ostatniej zmianie kodu):

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -SelfTest` | 0 | `SELFTEST PASS (59 cases)`, 12 s |
| `pwsh -NoProfile -File tools/probe-moonlight.ps1 -SelfTest` | 0 | `SELFTEST PASS (59 cases)`, 11 s |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` | 0 | ostatnia linia `probe-moonlight` |
| `uv run _bmad/method/scripts/tickets.py --project-root . status` | 0 | brak `problems` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.2` | 0 | `GATE PASS` (pierwszy i jedyny bieg), 2010 s wg czasów pliku logu |

- Bramka: `dotnet` 3814/0, `vitest` 2476/0, `vitest-edge` 112/0, `node` 357/0, `selftest` 5364/0; `PASS probe-moonlight [5.1]` i `[7]`; krok `selftests` 1135 s.
- Logi pełnych testów (kroki bramki), bez czerwonych testów: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\1.2-dev-test-1.log` (`dotnet test`), `...\1.2-dev-test-2.log` (`npm test`), `...\1.2-dev-test-3.log` (`npm run test:edge`). Log bramki: `...\1.2-dev-gate-1.log`, folder `...\1.2-gate`.
- INV-8: `git diff --name-only 78a91736 HEAD` nie pokazuje plików z listy Never.
- Instrukcja obok kodu: pytania skryptu i komenda są w obu takie same.
- Live: `not-applicable` (live checks off). Sondę z `-Manual` na UM760 uruchamia tylko użytkownik.

**Ryzyka:**
- Sonda nie biegła z prawdziwym klientem Moonlight ani hostem. Żądanie HTTP `serverinfo` i blok główny z `-Manual` nie mają testu.
- Sonda pyta tylko o adres lokalny hosta (ręczny, gdy lokalny pusty).
- Ticket 1.3 też zmienia `$NamedSelfTestFiles`.
