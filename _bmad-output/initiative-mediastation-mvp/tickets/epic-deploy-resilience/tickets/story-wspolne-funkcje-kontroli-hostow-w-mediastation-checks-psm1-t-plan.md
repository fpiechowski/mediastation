---
title: 'Wspólne funkcje kontroli hostów w MediaStation.Checks.psm1: Test-TcpPort, Get-WindowClass, Read-StandInEvents, Get-UnexpectedLogProblems, Get-Since i Get-Mark (A2, W2)'
type: 'refactor'
ticket: 21
created: '2026-11-27'
status: 'built'
baseline_revision: '1c3bfaa9e2c3602037dfefb0aa76de669495ff20'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-27. Ticket z drzewa: `tickets.py find _bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience 11.21` (worktree nie ma `core.active_initiative`, więc folder jest podany jawnie). Baza: master `1c3bfaa9e2c3602037dfefb0aa76de669495ff20`.

Ryzyko `medium` (wpis: `low`): produkt się nie zmienia, ale zmiana dotyka 8 kontroli i bramki scalenia `check-checks-module.ps1`. Dwóch z pięciu kontroli wpisu (`check-moonlight-host.ps1`, `check-moonlight-return.ps1`) nie wolno uruchomić na żywo (DW-349), a `check-home-s10.ps1` i `probe-moonlight-quit.ps1` też nie biegną na żywo w tym wpisie. Zły parametr w wywołaniu po preflight pokaże dopiero żywy przebieg.

<intent-contract>

## Intent

**Problem:** Kontrole hostów kopiują sześć funkcji pomocniczych (`Test-TcpPort` ×5, `Get-WindowClass` ×4, `Read-StandInEvents` ×3, `Get-UnexpectedLogProblems` ×3, `Get-Mark` ×4, `Get-Since` ×4), a wspólny moduł `tools/MediaStation.Checks.psm1` nie ma żadnej z nich. Kopie już się różnią (limit czasu, lista dozwolonych wpisów, odczyt uciętego logu), a reguła jednej kopii w `check-checks-module.ps1` ich nie widzi.

**Approach:** Jedna wersja każdej funkcji w module, z różnicami kopii jako parametrami z wartościami domyślnymi równymi dzisiejszemu zachowaniu każdego wywołania. Kontrole usuwają swoje kopie i wołają moduł. Nazwy dochodzą do listy `$moved` w `check-checks-module.ps1`, więc reguła jednej kopii pilnuje ich od teraz. Moduł dostaje przypadki zielone i czerwone każdej funkcji.

## Boundaries & Constraints

**Always:**
- Te same kroki, werdykty i kody wyjścia każdej kontroli. Jedyna różnica zachowania to `Read-StandInEvents` w `check-moonlight-host.ps1` przy uciętym albo złym wierszu (decyzja 2 w Design Notes).
- Zmiany tylko w `tools/`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i tym planie.
- `deferred-work.md` ma CRLF: diff pokazuje tylko nowe wiersze (`git -c core.autocrlf=false`), bez przepisania pliku.
- Komentarze i komunikaty po angielsku; plan i `deferred-work.md` po polsku.

**Never:**
- Zmiany w `src/`, `tests/`, `web/`, `_bmad/`.
- Żywe przebiegi `check-moonlight-host.ps1` i `check-moonlight-return.ps1` (DW-349: piszą `config\` użytkownika), `check-home-s10.ps1` (kopiuje i przywraca `apps.json` użytkownika) i `probe-moonlight-quit.ps1` (potrzebuje prawdziwego hosta Sunshine).
- Podział `check-moonlight-host.ps1` na pliki kroków (A4): odroczony (decyzja 4).
- Zmiana `Test-TcpPortListening` (decyzja 1); nowe wpisy w `tools/check-self-test-stubs.psd1`.
- Zmiana bloków `Add-Type` kontroli: ich `GetClassNameW` zostaje, bo `check-moonlight-host.ps1` i `probe-moonlight-quit.ps1` wołają je także z kodu C#.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `Test-TcpPort` otwarty | własny `TcpListener` na `127.0.0.1`, port 0 | `$true` | – |
| `Test-TcpPort` zamknięty | port zatrzymanego listenera; host `no-such-host.invalid` | `$false`, bez wyjątku | `catch` daje `$false` |
| `Test-TcpPort` limit | `-TimeoutMilliseconds` pominięty | 2000 ms, jak każda kopia | – |
| `Get-WindowClass` | uchwyt własnego okna WinForms; `[IntPtr]::Zero` | klasa `WindowsForms10.*`; `''` | – |
| `Read-StandInEvents` poprawny | 2 wiersze JSON (LF i CRLF), pusty wiersz | 2 zdarzenia z polami | – |
| `Read-StandInEvents` ucięty | 2 pełne wiersze i ucięty trzeci (`{"event":"key"`) | 2 zdarzenia, bez wyjątku | zły wiersz pominięty |
| `Read-StandInEvents` brak pliku / plik otwarty do zapisu | ścieżka bez pliku; plik otwarty przez strumień z `FileShare.ReadWrite` | 0 zdarzeń; zdarzenia z pliku | – |
| `Get-UnexpectedLogProblems` dozwolony | `warn` z nazwą z `-Allowed`; `info` spoza listy | 0 problemów | – |
| `Get-UnexpectedLogProblems` niedozwolony | `warn boom {a:1}`, `error` spoza listy | po wierszu `unexpected log warn: boom {"a":1}` | – |
| `Get-UnexpectedLogProblems` parametry | `commandFailed` z `errorCode` z `-AllowedCommandErrors` i spoza; `appStateChanged` `warn` `to: failed` z `-AllowFailedState` i bez; `to: background` z przełącznikiem | przepuszczone tylko: pasujący `errorCode`, `failed` z przełącznikiem | – |
| `Get-Mark` / `Get-Since` | fikstura logu przypadku `run-entries-since` (pid 4242), `-App` = `[pscustomobject]@{ Id = 4242 }` | `Get-Mark` = liczba `Get-RunEntries`; `Get-Since` = `Get-RunEntriesSince` z tym samym `-Mark` i `-Msg` | – |
| Kopia wraca | lokalna `function Test-TcpPort` dopisana do kontroli | `FAIL` reguły jednej kopii z `plik:linia` | – |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1` -- `Add-Type` `MediaStationChecks.Native` l. 24–37 (bez `GetClassNameW`); `Get-WindowTitleText` 697 (wzór funkcji okna); `Read-LogLines` 96 (wzór odczytu z `FileShare.ReadWrite`); `Get-RunEntriesSince` 755 i `Test-FailedStateEntry` 766 (do użycia); `Test-TcpPortListening` 1076; `Export-ModuleMember` 1434.
- Kopie (AST na bazie): `Test-TcpPort` w `check-moonlight-host.ps1:859`, `check-audio-tiles.ps1:757`, `check-moonlight-return.ps1:662`, `probe-moonlight-quit.ps1:157`, `check-home-s10.ps1:1293` (tylko ta ma `-TimeoutMilliseconds`, domyślnie 2000). `Get-WindowClass`: `check-moonlight-host.ps1:836`, `check-audio-tiles.ps1:818`, `check-moonlight-return.ps1:588` (`$native::GetClassNameW`), `check-home-s10.ps1:979` (`[MediaStationHomeS10.Native]`, strażnik `Zero`). `Read-StandInEvents`: `check-audio-tiles.ps1:826`, `check-moonlight-return.ps1:674` (`FileShare.ReadWrite`, zły wiersz pominięty), `check-moonlight-host.ps1:971` (`Get-Content`, zły wiersz rzuca). `Get-UnexpectedLogProblems`: `check-moonlight-host.ps1:267` (nadzbiór: `-AllowedCommandErrors`, `-AllowFailedState`), `check-audio-tiles.ps1:139`, `check-moonlight-return.ps1:224`. `Get-Mark`: `check-browserhost-restart.ps1:129`, `check-moonlight-host.ps1:868`, `check-moonlight-return.ps1:597`, `check-native-tracer.ps1:148`. `Get-Since`: te same pliki 131, 870, 599, 150 (ostatnia już woła `Get-RunEntriesSince`).
- `tools/check-netflix-playback.ps1:470` -- inna funkcja o nazwie `Get-Since` (stany odtwarzania z `Get-Playback`, bez `-Msg`), wywołania 501, 505, 537, 542, 545; nie ma `-SelfTest`.
- Wywołania w `-SelfTest`: `check-moonlight-host.ps1` 587–598 i `check-audio-tiles.ps1` 543–544, 632–635 wołają `Get-UnexpectedLogProblems`; po zmianie ćwiczą wersję modułu. Każda kontrola importuje moduł na początku (l. 54–114), przed blokiem `-SelfTest`.
- Komentarze kopii do usunięcia: `check-audio-tiles.ps1` 138, 756, 825; `check-moonlight-host.ps1` 867; `check-moonlight-return.ps1` 596.
- `tools/check-checks-module.ps1` -- `$moved` l. 99 (lista nazw modułu: reguła jednej kopii `Get-ModuleCopies` 113 i test `import` „exports exactly”); przypadek `run-entries-since` 867–869 (fikstura pid 4242); okno WinForms przypadku `Save-Evidence` 828; nagłówek z listą przypadków 1–90.
- `tools/check-self-test-stubs.psd1` -- dziś żaden self-test nie definiuje zaślepek tych nazw; zostaje bez zmian.
- `tools/check-run-entries.ps1` -- tylko czyta listę zaślepek; bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ostatni wpis DW-351 (l. 3681); wolne numery od DW-352; format jak DW-349.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- dodać sekcję „Host checks (ticket 11.21)” z funkcjami: `Test-TcpPort` (`-HostName`, `-Port`, `-TimeoutMilliseconds` = 2000; ciało kopii `check-home-s10`); `Get-WindowClass` (`-Handle`; `''` dla `Zero`; `GetClassNameW` z osobnego typu `MediaStationChecks.WindowClassNative`, z własnym strażnikiem `-as [type]`, żeby starszy `MediaStationChecks.Native` w sesji go nie ukrył); `Read-StandInEvents` (`-Path`; ciało kopii `check-moonlight-return`); `Get-UnexpectedLogProblems` (ciało i parametry kopii `check-moonlight-host`, z modułowym `Test-FailedStateEntry`); `Get-Mark` (`-App`: liczba `Get-RunEntries -ProcessId $App.Id`); `Get-Since` (`-App`, `-Mark`, `-Msg` = `''`: `Get-RunEntriesSince`). Komentarz każdej funkcji mówi, skąd pochodzi. Dopisać 6 nazw do `Export-ModuleMember`. -- jedna wersja.
- [x] `tools/check-moonlight-host.ps1`, `check-audio-tiles.ps1`, `check-moonlight-return.ps1`, `probe-moonlight-quit.ps1`, `check-home-s10.ps1`, `check-browserhost-restart.ps1`, `check-native-tracer.ps1` -- usunąć lokalne definicje sześciu funkcji i ich komentarze „Copy of ...”; wywołania bez zmian (te same nazwy i parametry). -- 23 kopie mniej.
- [x] `tools/check-netflix-playback.ps1` -- zmienić nazwę lokalnej `Get-Since` na `Get-PlaybackStatesSince` w definicji i 5 wywołaniach; ciało bez zmian. -- reguła jednej kopii liczy nazwy, a ta funkcja nie jest kopią (decyzja 3).
- [x] `tools/check-checks-module.ps1` -- dopisać 6 nazw do `$moved`. Dodać przypadki z macierzy: `tcp-port-open`, `tcp-port-closed` (też host `.invalid`), `window-class-own-window` (w przypadku okna WinForms, przed zniszczeniem okna), `window-class-zero`, `standin-events-valid`, `standin-events-truncated`, `standin-events-missing`, `standin-events-shared-write`, `unexpected-log-allowed`, `unexpected-log-not-allowed` (dokładny wiersz), `unexpected-log-command-errors`, `unexpected-log-failed-state`, `mark-and-since` (przy fiksturze `run-entries-since`). Pliki tymczasowe w folderze tymczasowym usuwanym w `finally`; listener zatrzymany w `finally`. Uzupełnić nagłówek. -- zielone i czerwone przypadki każdej funkcji.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis DW-352 (format DW-349, `owner: epic-deploy-resilience`, `status: open`): podział `check-moonlight-host.ps1` (1630 linii, 71 funkcji) na pliki kroków jak `check-netflix-dpad/` (A4, W2 retro epic-moonlight-native), z powodem z decyzji 4 i warunkiem: po DW-349. Nowy wpis DW także dla każdej luki znalezionej w budowie (od DW-353).

**Acceptance Criteria:**
- Given drzewo po zmianie, when uruchamiam `git grep -niE "^\s*function\s+(Test-TcpPort|Get-WindowClass|Read-StandInEvents|Get-UnexpectedLogProblems|Get-Since|Get-Mark)\b" -- tools`, then wynik ma dokładnie 6 wierszy, wszystkie w `tools/MediaStation.Checks.psm1`.
- Given drzewo po zmianie, when uruchamiam `-SelfTest` kontroli `check-moonlight-host`, `check-audio-tiles`, `check-moonlight-return`, `probe-moonlight-quit`, `check-home-s10`, `check-browserhost-restart` i `check-native-tracer` w 5.1 i pwsh 7, then każdy kończy się tym samym kodem i tymi samymi wierszami `PASS` co na bazie `1c3bfaa`.
- Given drzewo po zmianie, when uruchamiam `check-checks-module.ps1` w 5.1 i pwsh 7, then każdy przypadek z macierzy drukuje `PASS`, a kod jest 0; po tymczasowym dopisaniu `function Test-TcpPort { }` do `check-audio-tiles.ps1` wiersz `FAIL` reguły jednej kopii wskazuje `check-audio-tiles.ps1:<linia> Test-TcpPort` (zmiana cofnięta).
- Given baza `1c3bfaa` i HEAD gałęzi na UM760, when uruchamiam w obu `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2`, then oba przebiegi mają ten sam kod wyjścia i ten sam rodzaj wiersza `VERDICT`, a hash `%LOCALAPPDATA%\MediaStation\config` jest ten sam przed i po.

## Implementation Notes

Dev 11.21 (2026-11-27), ran on UM760 (MEDIASTATION). Baza porównawcza: worktree `1c3bfaa` w `%TEMP%\ms-1121-baseline` (przebiegi `-SelfTest` przed zmianą), po zmianie ten sam runner na gałęzi.

- `tools/MediaStation.Checks.psm1`: sekcja „Host checks (ticket 11.21)” z `Test-TcpPort`, `Get-WindowClass`, `Read-StandInEvents`, `Get-UnexpectedLogProblems`, `Get-Mark`, `Get-Since`; 6 nazw w `Export-ModuleMember`; nowy typ `MediaStationChecks.WindowClassNative` (`GetClassNameW`) z własnym strażnikiem `-as [type]` (decyzja planu). Ciała kopii bez zmian: `Test-TcpPort` i `Get-WindowClass` z `check-home-s10`, `Read-StandInEvents` z `check-moonlight-return`, `Get-UnexpectedLogProblems` z `check-moonlight-host`, `Get-Mark` jak kopie, `Get-Since` jako wywołanie `Get-RunEntriesSince` (jak w `check-native-tracer`).
- Siedem kontroli (`check-moonlight-host`, `check-audio-tiles`, `check-moonlight-return`, `probe-moonlight-quit`, `check-home-s10`, `check-browserhost-restart`, `check-native-tracer`): lokalne definicje i komentarze „Copy of ...” usunięte (skrypt z liczeniem nawiasów, potem przegląd diffu). Wywołania bez zmian.
- `tools/check-netflix-playback.ps1`: lokalna `Get-Since` → `Get-PlaybackStatesSince` (definicja i 5 wywołań), ciało bez zmian.
- `tools/check-checks-module.ps1`: 6 nazw w `$moved`; 13 nowych przypadków z macierzy (`tcp-port-open`, `tcp-port-closed`, `window-class-own-window`, `window-class-zero`, `standin-events-valid`, `-truncated`, `-missing`, `-shared-write`, `unexpected-log-allowed`, `-not-allowed`, `-command-errors`, `-failed-state`, `mark-and-since`); nagłówek uzupełniony. Liczba wierszy `PASS`: 133 → 146 w obu edycjach.
- `deferred-work.md`: DW-352 (podział `check-moonlight-host.ps1`, A4), dopisany z CRLF; `git -c core.autocrlf=false diff` pokazuje tylko nowe wiersze.
- Pliki robocze mają CRLF (indeks LF, `autocrlf`): edycje przez skrypt z zachowaniem CRLF.
- Przegląd (4 soczewki) dał DW-353: `Get-FileState` (×2) i `Get-RunMark` zostają kopiami, bo nie ma ich na liście wpisu. Dwie poprawki z przeglądu: DW-352 (liczby z bazy, `origin`), przypadek `unexpected-log-failed-state` z `-ceq`.

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 6, false 10, maybe-false 4
- findings:
  - `[false]` `[reject]` (Blind 1) Plan sprzeczny sam ze sobą: status, pola wyboru, „Auto Run Result” — plan z chwili przeglądu to stan w trakcie budowy; Finalize go uzupełnia. Naprawa to edycja planu, więc odrzucona.
  - `[false]` `[reject]` (Blind 2) W planie brak dowodów weryfikacji — dowody wpisuje Finalize („Verification performed”); naprawa to edycja planu.
  - `[low]` `[reject]` (Blind 3, Edge 1) `Read-StandInEvents` pomija każdy zły wiersz, bez śladu — to decyzja 2 planu (jedyna dozwolona zmiana zachowania); licznik pominiętych wierszy to nowa gałąź, a wiersz pominięty w jednym odczycie wraca w następnym.
  - `[low]` `[reject]` (Blind 4) Brak przypadku z jednym zdarzeniem i opisu rozwijania tablicy — kopie miały ten sam kształt wyniku, kontrole opakowują wywołania w `@()` albo przekazują do `[object[]]`; bez `StrictMode` nic nie rzuci.
  - `[low]` `[defer]` (Blind 5) Kopie `Get-FileState` (×2) i `Get-RunMark` (= `Get-Mark`) zostają w `check-audio-tiles.ps1` i `check-moonlight-return.ps1` — sprawdzone w kodzie, istnieją; nie ma ich na liście wpisu, więc to nie jest skutek tej zmiany. DW-353.
  - `[false]` `[reject]` (Blind 6) Martwe deklaracje `GetClassNameW` w `Add-Type` kontroli — plan (Never) każe je zostawić; usunięcie członka P/Invoke bez dowodu na żywo to ryzyko bez korzyści.
  - `[low]` `[patch]` (Blind 7) DW-352 podaje liczby z bazy bez zaznaczenia, a `origin` miesza Dev i plan — poprawione w DW-352 („na bazie `1c3bfaa`”, `origin` Dev 11.21).
  - `[maybe-false]` `[reject]` (Blind 8, Edge 2, Verification Gap other) `tcp-port-closed` może paść przy resolverze, który podmienia NXDOMAIN, albo przy zajętym zwolnionym porcie — macierz planu wymaga hosta `no-such-host.invalid` i zatrzymanego listenera; ryzyko małe, a obejście dodaje gałąź do bramki scalenia. Rozstrzygnęłoby go pojawienie się FAIL na innej maszynie.
  - `[low]` `[reject]` (Blind 9) `mark-and-since` zależy od fikstury `run-entries-since` — zależność jest nazwana w komentarzu przypadku, przypadki stoją obok siebie.
  - `[low]` `[patch]` (Blind 10) `unexpected-log-failed-state` porównuje przez `-like` — zmienione na `-ceq` z pełnym wierszem `unexpected log warn: appStateChanged {"to":"background"}`.
  - `[false]` `[reject]` (Blind 11) `Get-Mark` i `Get-Since` bez sprawdzenia `$null` w `-App` — kopie miały to samo ciało; wszyscy wołający przekazują `$app` z `Start-Process`; nowy strażnik zmieniłby zachowanie.
  - `[false]` `[reject]` (Blind 12) Komentarze za długie dla ASD-STE100 — komentarze są zdaniami po angielsku, wiele z nich przeniesionych z kopii bez zmiany; to kwestia stylu bez skutku.
  - `[maybe-false]` `[reject]` (Edge 3) `window-class-zero`: uchwyt zniszczonego okna może zostać użyty ponownie — okno tego procesu, odczyt w tej samej chwili; wymagałoby czasu i ponownego użycia wartości uchwytu; jeśli FAIL się pojawi, rozstrzygnie to `IsWindow`.
  - `[false]` `[reject]` (Verification Gap) brak luk — raport bez zarzutu.
  - `[false]` `[reject]` (Intent 1) Plik `check-self-test-stubs.psd1` bez zmian: zostaje bez zmian — plan (Never): żaden self-test nie definiuje zaślepek tych nazw; przypadki są w module, zgodnie z `verify` („przypadki ... we wspólnym module”).
  - `[maybe-false]` `[reject]` (Intent 2) Przypadki nie siedzą w `-SelfTest` pięciu kontroli — `verify` żąda ich „we wspólnym module”; `-SelfTest` kontroli przechodzi z tymi samymi wierszami co baza (porównane).
  - `[maybe-false]` `[reject]` (Intent 3) Przebieg na żywo na stand-inie nie jest zapisany w diffie — to etap E2E (`fp-e2e`), nie dev; plan go nazywa w Verification.
  - `[false]` `[reject]` (Intent 4) „Bez zmiany zachowania” a `Read-StandInEvents` i `Get-WindowClass` — jedyna dozwolona zmiana (decyzja 2) i strażnik `Zero`, który daje ten sam wynik (decyzja 5).
  - `[false]` `[reject]` (Intent 5) Zakres: siedem kontroli, nie pięć, i zmiana nazwy w `check-netflix-playback.ps1` — zgodne z planem (zakres z AST na bazie; decyzja 3).
  - `[false]` `[reject]` (Intent 6) A4 odroczony do DW-352 — dozwolone przez opis wpisu („jeśli nie, zostaje odroczony z powodem w planie”).

## Design Notes

Decyzje (2026-11-27 (auto), Plan 11.21, ran on UM760):
1. `Test-TcpPort` to nie `Test-TcpPortListening`. `Test-TcpPortListening` czyta tabelę lokalnych gniazd nasłuchu (port na tej maszynie, bez hosta), a `Test-TcpPort` łączy się z hostem (Sunshine na innej maszynie) z limitem czasu. Moduł ma więc obie funkcje.
2. `Read-StandInEvents`: jedna wersja odporna na zły wiersz (kopia `check-moonlight-return`), bez parametru „strict”. Kopia `check-moonlight-host` rzucała przy wierszu, który stand-in jeszcze pisze; to wyścig czytania i zapisu, nie werdykt produktu. Przy poprawnym logu wynik jest ten sam. Wiersz pominięty w jednym odczycie wraca w następnym, bo kontrola czyta plik od początku.
3. `Get-Since` w `check-netflix-playback.ps1` nie jest kopią (zwraca stany odtwarzania, nie wpisy logu), więc nie przechodzi do modułu. Dostaje nową nazwę, bo reguła jednej kopii sprawdza nazwy, a `-SelfTest` tej kontroli nie ma: parser i `check-checks-module.ps1` to jej dowód. Inne wyjątki od przeniesienia: brak.
4. A4 (podział `check-moonlight-host.ps1` na pliki kroków) jest odroczony do DW-352. Podział przenosi około 1000 linii kontroli, której nie wolno uruchomić na żywo przed DW-349. Dowodem byłby tylko `-SelfTest`, a diff przeniesienia i diff podziału w jednym przebiegu nie dają się sprawdzić osobno. Wpis 19 (Refactor sweep) obejmuje tylko kontrole tej epiki (L2), więc podział dostaje własny wpis rejestru.
5. Różnice kopii są parametrami z wartościami domyślnymi dzisiejszych wywołań: `-TimeoutMilliseconds` = 2000; `-AllowedCommandErrors` = `@()` i bez `-AllowFailedState` dla `check-audio-tiles` i `check-moonlight-return`. Strażnik `Zero` w `Get-WindowClass` nie zmienia wyniku: `GetClassNameW` dla `Zero` też daje `''`.

Lista przeniesień (cel z `verify`): `Test-TcpPort` 5 → 1 (5 kopii mniej), `Get-WindowClass` 4 → 1 (4), `Read-StandInEvents` 3 → 1 (3), `Get-UnexpectedLogProblems` 3 → 1 (3), `Get-Mark` 4 → 1 (4), `Get-Since` 4 → 1 (4); razem 23 kopie mniej. Dev potwierdza liczby w Verification.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-<x>.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-<x>.ps1 -SelfTest` dla `<x>` = `moonlight-host`, `audio-tiles`, `moonlight-return`, `home-s10`, `browserhost-restart`, `native-tracer`, oraz to samo dla `tools/probe-moonlight-quit.ps1` -- przed zmianą (baza) i po: ten sam kod (0) i te same wiersze `PASS`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- każde exit 0, w tym nowe przypadki i reguła jednej kopii.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- exit 0 (kontrola scalenia, około 7 min).
- Polecenie `git grep` z pierwszego kryterium -- 6 wierszy w module.
- Dowód czerwieni: dopisana `function Test-TcpPort { }` w `check-audio-tiles.ps1` daje `FAIL` reguły jednej kopii; po cofnięciu exit 0 i `git diff` tego dopisku pusty.
- Parser `[System.Management.Automation.Language.Parser]::ParseFile` pod 5.1 i 7 na każdym zmienionym pliku `tools/` -- 0 błędów.
- `dotnet test MediaStation.slnx` -- 0 porażek (kontrola scalenia; znane wahania DW-344, DW-348, `ForegroundTextSinkNotepadTests`, `OskWindowCornerHoverTests` zapisać z nazwą i powtórką, bo gałąź nie dotyka `src/` ani `tests/`).
- `git diff --stat 1c3bfaa9e2c3602037dfefb0aa76de669495ff20 -- src/ tests/ web/ _bmad/` -- puste.

**E2E (fp-e2e stage):**
- Linia bazowa i przebieg po zmianie `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2` na UM760 (kontrola z izolowanym data rootem, `config\` użytkownika tylko czytany). Baza: `git worktree add --detach "$env:TEMP\ms-1121-baseline" 1c3bfaa9e2c3602037dfefb0aa76de669495ff20`, przebieg z tego folderu, potem `git worktree remove`. Potem ten sam przebieg z worktree gałęzi. Zapisać kod wyjścia i wiersz `VERDICT` obu; oczekiwane: ten sam kod i ten sam rodzaj werdyktu (przy stand-inach `VERDICT not applicable: ...; stand-in assertions passed`, kod 2). Hash `%LOCALAPPDATA%\MediaStation\config` (`Get-FolderHash`) przed i po każdym przebiegu ten sam. Gdy baza kończy się `could not run` (np. brak sieci dla `example.com` albo urządzenia audio), werdykt E2E to `not-applicable` z tym powodem, jeśli przebieg gałęzi kończy się tak samo.
- Gałęzie, które nie biegną na żywo, zapisać jawnie: `check-moonlight-host.ps1` i `check-moonlight-return.ps1` (DW-349), `check-home-s10.ps1` (pisze `apps.json` użytkownika), `probe-moonlight-quit.ps1` (prawdziwy host Sunshine), `Test-TcpPort` na żywym hoście i `Get-Mark`/`Get-Since` na żywym logu (pokryte przypadkami modułu i `-SelfTest`).
- Do zbiorczego odbioru na UM760: nic nowego; zmiana dotyczy tylko kontroli.

## Auto Run Result

Status: built (Dev 11.21, 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series).

**Zmiana.** Sześć funkcji (`Test-TcpPort`, `Get-WindowClass`, `Read-StandInEvents`, `Get-UnexpectedLogProblems`, `Get-Mark`, `Get-Since`) jest w `tools/MediaStation.Checks.psm1` i eksportowane; kontrole je importują. Lista przeniesień (liczba usuniętych kopii): `Test-TcpPort` 5 → 1 (5), `Get-WindowClass` 4 → 1 (4), `Read-StandInEvents` 3 → 1 (3), `Get-UnexpectedLogProblems` 3 → 1 (3), `Get-Mark` 4 → 1 (4), `Get-Since` 4 → 1 (4); razem 23 kopie mniej (zgodnie z celem planu). Wyjątki od przeniesienia: brak (lokalna `Get-Since` w `check-netflix-playback.ps1` to inna funkcja, zmieniona na `Get-PlaybackStatesSince`).

**Pliki.**
- `tools/MediaStation.Checks.psm1` — 6 funkcji, typ `MediaStationChecks.WindowClassNative`, eksporty.
- `tools/check-moonlight-host.ps1`, `check-audio-tiles.ps1`, `check-moonlight-return.ps1`, `probe-moonlight-quit.ps1`, `check-home-s10.ps1`, `check-browserhost-restart.ps1`, `check-native-tracer.ps1` — lokalne kopie i komentarze „Copy of” usunięte.
- `tools/check-netflix-playback.ps1` — `Get-Since` → `Get-PlaybackStatesSince` (definicja + 5 wywołań).
- `tools/check-checks-module.ps1` — 6 nazw w `$moved`, 13 nowych przypadków, nagłówek.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-352 (podział `check-moonlight-host.ps1`, A4, odroczony) i DW-353 (`Get-FileState` ×2 i `Get-RunMark`), CRLF zachowany (`git -c core.autocrlf=false diff`: tylko nowe wiersze).
- Ten plan.

**Przegląd (thorough, 4 soczewki, 20 wierszy w logu).** Patche: 2 (oba low): DW-352 (liczby z bazy, `origin`) i `-ceq` w `unexpected-log-failed-state`. Odroczone: 1 (low): kopie `Get-FileState` ×2 i `Get-RunMark` → DW-353. Odrzucone: reszta, każde z powodem w logu (m.in. pominięcie złego wiersza w `Read-StandInEvents` = decyzja 2, możliwa niestabilność `tcp-port-closed` przy resolverze z podmianą NXDOMAIN i brak `-SelfTest` na stub = zgodne z planem). Patche wg wagi: high 0, medium 0, low 2. `followup_review_recommended: false`.

**Weryfikacja (UM760).**
- `-SelfTest` siedmiu kontroli (`check-moonlight-host`, `check-audio-tiles`, `check-moonlight-return`, `probe-moonlight-quit`, `check-home-s10`, `check-browserhost-restart`, `check-native-tracer`) w 5.1 i pwsh 7, baza `1c3bfaa` (worktree `%TEMP%\ms-1121-baseline`) i gałąź: wszystkie exit 0; wiersze `PASS` identyczne (audio-tiles 119, moonlight-host 161, moonlight-return 87, native-tracer 35, browserhost-restart 3; pełny wynik `check-home-s10` 90 wierszy i `probe-moonlight-quit` 16 wierszy bez różnic po usunięciu znaczników czasu).
- `check-checks-module.ps1` w 5.1 i pwsh 7: exit 0, 146 `PASS` (baza 133, +13 przypadków); po poprawkach z przeglądu powtórzone, bez zmian. `check-run-entries.ps1` w obu: exit 0.
- Dowód czerwieni: dopisana `function Test-TcpPort { }` w `check-audio-tiles.ps1` → `FAIL single-source: defined outside the module: check-audio-tiles.ps1:1527 Test-TcpPort`, exit 1; po cofnięciu (przywrócone bajty pliku) exit 0.
- `git grep` z pierwszego kryterium: 6 wierszy, wszystkie w `tools/MediaStation.Checks.psm1`.
- `run-all-check-selftests.ps1`: 5.1 `SELFTESTS PASS: 24 checks x 2 editions, 409.5 s (0 failed runs)`, pwsh 7 `SELFTESTS PASS: 24 checks x 2 editions, 405.9 s (0 failed runs)`.
- Parser (`ParseFile`) na wszystkich plikach `tools/`: pwsh 7 — 0 błędów; 5.1 — tylko `pause-measure.ps1` (`#Requires 7`, bez zmian względem bazy).
- `dotnet test MediaStation.slnx`: exit 0. Gałąź nie dotyka `src/` ani `tests/`.
- `git diff --stat 1c3bfaa -- src/ tests/ web/ _bmad/`: puste.
- Bez przebiegów na żywo (zgodnie z briefem; E2E robi etap `fp-e2e`): `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2` baza vs gałąź z hashem `config\`.

**Ryzyka.** Zły parametr w wywołaniu po preflight pokaże dopiero żywy przebieg (4 z 5 kontroli nie biegną na żywo: DW-349 i hardware); mitygacje: identyczne wiersze `-SelfTest`, nazwy i pozycje parametrów jak w kopiach, przypadki modułu. Jedyna zmiana zachowania: `Read-StandInEvents` w `check-moonlight-host.ps1` pomija zły wiersz zamiast rzucać (decyzja 2).

## E2E checks

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). HEAD: `83d93dfdce8e32a6cba81cd9546e9e86ee610028`. Czas: 2026-11-27, 06:22–06:26 (czas lokalny). E2E 11.21, próba 1.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Baza `1c3bfaa`: `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2` | z `%TEMP%\ms-1121-baseline` (`git worktree add --detach`), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2` | pass: exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (100 s) | log `%TEMP%\ms-1121-base-run.txt`; evidence `%LOCALAPPDATA%\MediaStation\logs\audio-tiles-20261127-062225` |
| HEAD: ten sam przebieg | z worktree gałęzi, to samo polecenie | pass: exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (105 s) | log `%TEMP%\ms-1121-head-run.txt`; evidence `%LOCALAPPDATA%\MediaStation\logs\audio-tiles-20261127-062411` |
| Hash `config\` użytkownika (`Get-FolderHash`) przed i po każdym przebiegu | `Get-FolderHash -Folder %LOCALAPPDATA%\MediaStation\config` | pass: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` przed bazą, po bazie i po HEAD | wynik poleceń; kontrola sama też to sprawdza (wiersz `cleanup`, brak problemu) |
| Porównanie wierszy obu przebiegów | oba logi po usunięciu godzin, znaczników czasu, ścieżek i pid | pass: 37 wierszy w obu; różnią się tylko ścieżka katalogu, nazwa zadania testowego, pid i znacznik czasu | `Compare-Object` |
| Lista przeniesień (liczba usuniętych kopii) | `git grep -nciE "^\s*function\s+(Test-TcpPort\|Get-WindowClass\|Read-StandInEvents\|Get-UnexpectedLogProblems\|Get-Since\|Get-Mark)\b" -- tools` na bazie i na HEAD | pass: baza 24 definicje w 8 plikach (audio-tiles 4, browserhost-restart 2, home-s10 2, moonlight-host 6, moonlight-return 6, native-tracer 2, probe-moonlight-quit 1, netflix-playback 1); HEAD 6, wszystkie w `tools/MediaStation.Checks.psm1`. 24 − 1 (`Get-Since` z `check-netflix-playback.ps1`, zmieniona na `Get-PlaybackStatesSince`, nie kopia) = 23 usunięte kopie: `Test-TcpPort` 5, `Get-WindowClass` 4, `Read-StandInEvents` 3, `Get-UnexpectedLogProblems` 3, `Get-Mark` 4, `Get-Since` 4 | wynik poleceń |

Uwaga do bazy: pierwszy przebieg bazy skończył się `could not run` (`package.ps1 exit 1`), bo świeży worktree bazy nie miał przywróconych pakietów projektów testowych (`NETSDK1004`, brak `tests\MediaStation.Core.Tests\obj\project.assets.json`). Po `dotnet restore MediaStation.slnx` w worktree bazy przebieg powtórzono (wynik w tabeli). To sprawa tymczasowego worktree, nie zmiany. Warto dopisać `dotnet restore` do kroku bazy w przyszłych planach.

Gałęzie, które nie biegły na żywo (jawnie): `check-moonlight-host.ps1` i `check-moonlight-return.ps1` (DW-349, piszą `config\` użytkownika), `check-home-s10.ps1` (pisze `apps.json` użytkownika), `probe-moonlight-quit.ps1` (potrzebuje prawdziwego hosta Sunshine), `Test-TcpPort` na żywym hoście (w `check-audio-tiles.ps1` wywołanie w l. 1244 jest tylko przy prawdziwym hoście; stand-in je omija), `Get-Mark` i `Get-Since` na żywym logu (`check-audio-tiles.ps1` ich nie woła). Pokrycie tych gałęzi: przypadki `check-checks-module.ps1` i `-SelfTest` (Dev, plan, Verification). Na żywo przebieg ćwiczy ze stand-inem: `Get-WindowClass` (wiersz `Moonlight window class SDL_app`, l. 1369) i `Read-StandInEvents` (l. 1477) z modułu; kontrola doszła do `summary` i werdyktu bez błędu parametru. Netflix to stand-in; konto użytkownika nietknięte.
E2E verdict: pass
