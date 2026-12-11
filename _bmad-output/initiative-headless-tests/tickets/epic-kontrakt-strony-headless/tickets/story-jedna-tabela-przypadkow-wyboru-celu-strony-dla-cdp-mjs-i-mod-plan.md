---
title: 'Jedna tabela przypadków wyboru celu strony dla cdp.mjs i modułu PowerShella'
type: refactor
ticket: '21'
created: '2026-12-11'
status: built
baseline_revision: 'c237ae5a1013cd2d00c411cbe61059e4e50373bd'
route: full
route_source: pinned
risk: low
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

**Problem:** Reguła wyboru celu strony istnieje dwa razy: `selectPageTarget` (`tools/cdp.mjs:56-62`) i `Select-CdpPageTarget` (`tools/MediaStation.Checks.psm1:1125-1143`). Każda strona ma własną tabelę przypadków pisaną ręcznie (`tools/cdp.test.mjs:557-581`, `tools/check-checks-module.ps1:1874-1914`), a tabele już się różnią: dla `null` JS rzuca „must be an array”, PowerShell „no page target among 0 targets”. Jedyna ochrona to komentarz „change both together”, a komentarz `cdp.mjs:54-55` mówi o „tickecie 6” w czasie przyszłym (retro epiki, R2, D7, D13).

**Approach:** Nowy plik danych `tools/fixtures/cdp-targets.json` ma wszystkie przypadki (lista celów i wynik: `id` wybranego celu albo tekst błędu). `cdp.test.mjs` i przypadki `check-checks-module.ps1` czytają ten plik i nie mają już własnych tabel. `null` ma jedną odpowiedź: pusta lista (decyzja `(auto)` w Design Notes); zmienia się tylko kod JS. Komentarze opisują stan po 4.6 i tabelę.

## Boundaries & Constraints

**Always:**
- Tabela: `tools/fixtures/cdp-targets.json`, ASCII, jeden obiekt `{ "comment": "<po angielsku: co to jest, kto czyta, zasada zmiany>", "cases": [ ... ] }`. Wiersz: `name` (`^[a-z0-9-]+$`, unikalna), `targets` (`null` albo tablica, której elementy to obiekty celu albo `null`), i dokładnie jedno z: `expect` (`id` wybranego celu; `id` są unikalne w wierszu) albo `error` (tekst, który komunikat błędu zawiera, np. `no page target among 0 targets (0 of type page)`). Obiekt celu: `id`, `type`, `url` (może go nie być), `webSocketDebuggerUrl` = `ws://127.0.0.1:1/devtools/page/<id>`. Wiersz błędu ma nazwę z przedrostkiem `refuses-`.
- Wiersze (17, suma obu dzisiejszych tabel i dwóch nowych dla elementów `null`): wybór — `sync-dialog-and-blank`, `blank-wins-over-a-site`, `blank-first-then-a-site`, `blank-wins-in-a-mixed-list` (JS `:564`: sync, blank, devtools, `background_page`, `service_worker` na `about:blank`), `no-blank-skips-devtools-and-edge`, `the-first-site-wins` (JS `:573`), `other-types-do-not-count`, `a-blank-of-another-type-does-not-win`, `the-type-has-a-case`, `url-is-no-string` (cel bez `url`), `the-test-page-after-navigations`, `a-null-item-is-no-target` (`[null, blank]` → `blank`); błąd — `refuses-empty-list`, `refuses-null`, `refuses-only-other-types`, `refuses-only-edge-and-devtools-pages`, `refuses-only-null-items` (`[null, null]` → `among 0 targets (0 of type page)`). Wartości z dzisiejszych przypadków (`check-checks-module.ps1:1876-1906`, `cdp.test.mjs:559-579`).
- JS (`tools/cdp.test.mjs`): w miejscu testów `:557-581` jeden `test` na wiersz, nazwa `selectPageTarget table: <name>`. `expect`: zwrócony obiekt to ten sam obiekt co cel z tym `id` w `targets` wiersza (`assert.equal`). `error`: `assert.throws` i komunikat zawiera `error`. Test `selectPageTarget table: the shape`: plik się czyta i parsuje, co najmniej 1 wiersz, nazwy unikalne i zgodne ze wzorem, każdy wiersz ma dokładnie jedno z `expect`/`error`, `expect` jest `id` w wierszu, jest wiersz z `targets: null`. Jeden test tylko JS (poza tabelą, z komentarzem dlaczego): `undefined` daje ten sam błąd co wiersz `refuses-null`; string, obiekt i liczba dają `must be an array`.
- PowerShell (`tools/check-checks-module.ps1`): w miejscu `$pickCases`/`$noPageCases` (`:1875-1914`) pętla po wierszach tabeli, `Report -Name "select-cdp-page-target-<name>"`. `expect`: `$picked.id -ceq expect` i `$picked.webSocketDebuggerUrl` równy temu celu wiersza. `error`: brak wyniku i komunikat zawiera `error` (porównanie zwykłe, nie `-like`). Przypadek `select-cdp-page-target-table`: te same warunki kształtu co test JS; brak pliku albo zły JSON to `CASE FAIL` tego przypadku, nie wyjątek, który kończy skrypt. Przypadek `select-cdp-page-target-from-json` (`:1896-1901`, wiązanie parametru w 5.1) zostaje.
- `tools/cdp.mjs`: `null` i `undefined` to pusta lista; element `null` nie jest celem i nie wchodzi do liczby celów w komunikacie (jak `$all` w PS); inna wartość niebędąca tablicą nadal rzuca `must be an array`. Komentarz `:51-55` opisuje regułę, odpowiedź dla `null`, regułę w module PS od 4.6 (`Select-CdpPageTarget`) i tabelę jako wspólne przypadki obu stron; bez „ticket 6” w czasie przyszłym.
- `tools/MediaStation.Checks.psm1`: tylko komentarz `:1126-1130` (nazywa tabelę); kod `Select-CdpPageTarget` bez zmian.
- `tools/check-checks-module.ps1` pomoc `:92-94` opisuje przypadki z tabeli, `select-cdp-page-target-table` i `-from-json`; komentarz `:1874` nazywa tabelę.
- Pliki `.ps1`/`.psm1`/`.mjs` zostają ASCII, bez BOM, w repo LF (`i/lf`), w worktree CRLF. Edycje przez narzędzie PowerShell albo skrypt w pliku poza repo (`%TEMP%\mediastation-briefs\4.21-edit-*`); po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko moje linie (AGENTS.md, „Known pitfalls”).

**Never:**
- `Start-CheckBrowser` i stary filtr DW-409 w żywych narzędziach (DW-NEW-retro-kontrakt-2); `web/page/**` (4.23 scala równolegle); `tools/run-gates.ps1`, `tools/coverage-map.json`, ADR-y, `ci.yml`, `release.yml` (4.24); typy `tools/cdp.d.mts`; architektura; wpis DW-410; tekst starszych wpisów DW; inne tickety.
- Kod `Select-CdpPageTarget`, 7 przypadków Edge, reguły AST z 4.20 (`edge-cases-called`, `edge-only-runs-the-seven-cases`) i ich próby.
- Edge z oknem, konto Netflix, żywy check `tools/check-*`, aplikacja MediaStation, bieg `check-checks-module.ps1` bez `-NoDesktop` i bez `-EdgeOnly`, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tabela bez zmian | `node --test tools/cdp.test.mjs`; `check-checks-module.ps1 -NoDesktop` w 5.1 i 7 | JS: 17 testów wierszy + `the shape` + test tylko JS zielone, kod 0; PS: 17 × `CASE PASS select-cdp-page-target-<name>`, `CASE PASS select-cdp-page-target-table`, `-from-json`, kod 0 | — |
| `null` | wiersz `refuses-null` | JS i PS: błąd z `no page target among 0 targets (0 of type page)` | JS już nie `must be an array` |
| Element `null` | `a-null-item-is-no-target`, `refuses-only-null-items` | `blank`; błąd `among 0 targets (0 of type page)` w obu | — |
| JS `undefined`, string, obiekt | test tylko JS | `undefined` jak `null`; reszta `must be an array` | poza tabelą: parametr `[object[]]` w PS robi z jednego obiektu listę |
| Wiersz zmieniony z kodem JS, PS bez zmian | `the-type-has-a-case`: `expect` → `upper`, JS porównuje `type` bez wielkości liter | JS zielony, PS: `CASE FAIL select-cdp-page-target-the-type-has-a-case`, kod 1 | jednorazowy bieg dev, pliki przywrócone |
| Wiersz zmieniony z kodem PS, JS bez zmian | ten sam wiersz, PS `-ieq 'page'` | PS zielony, JS: czerwony test `selectPageTarget table: the-type-has-a-case`, kod 1 | jw. |
| Brak tabeli albo zły JSON | plik usunięty (jednorazowo) | JS: test `the shape` czerwony; PS: `CASE FAIL select-cdp-page-target-table`, kod 1, skrypt biegnie dalej | FAIL, nie SKIP ani wyjątek |

</intent-contract>

## Code Map

- `tools/cdp.mjs` (CRLF w worktree) -- `selectPageTarget` `:56-62`, komentarz `:51-55`; jedyny wywołujący w kodzie: `:443` (lista z `/json/list` w pętli z `catch`, więc nowy komunikat dla `null` nic nie zmienia w zachowaniu). Zmiana: początek funkcji (`null`/`undefined` → `[]`, odfiltrowanie elementów `null` przed liczeniem), komentarz.
- `tools/cdp.test.mjs` (1218 linii) -- importuje już `readFileSync` (`:9`) i `selectPageTarget` (`:14`); sekcja „The choice of the page target (DW-409)” `:557-581` (pomocnik `page` `:559` używany tylko tam — sprawdzić `grep` przed usunięciem). Nowa ścieżka tabeli: `new URL('./fixtures/cdp-targets.json', import.meta.url)`.
- `tools/MediaStation.Checks.psm1` -- `Select-CdpPageTarget` `:1125-1143`: `[object[]]$Targets`, `$all` bez `$null`, `type -ceq 'page'`, `url -is [string]`, komunikat `Select-CdpPageTarget: no page target among <all> targets (<pages> of type page)`. Kod bez zmian; komentarz `:1126-1130`. Inni wywołujący: `:1233`, `check-checks-module.ps1:376`, `:380` (bez zmian).
- `tools/check-checks-module.ps1` (2270 linii po 4.20) -- pomoc `:92-94`; przypadki `:1874-1914` (`New-CdpTarget`, `$pickCases` 8 wierszy, `-from-json`, `$noPageCases` 4 wiersze); `Report` przez `Write-CaseResult` z `$caseLedger` (druga linia tej samej nazwy rzuca: nazwy wierszy muszą być unikalne). Ścieżka tabeli od `$PSScriptRoot` (`fixtures\cdp-targets.json`); czytanie `Get-Content -Raw -Encoding UTF8 | ConvertFrom-Json` (5.1: `"targets": null` → `$null`, `[]` → pusta tablica).
- `tools/fixtures/` -- istnieje; wzór pliku wspólnego dla dwóch języków: `osk-replay-walks.json` (xUnit i `check-run-entries.ps1`). Brak strażnika listy plików folderu.
- Do odczytu: `tools/run-gates.ps1` krok 9 (`node --test tools/*.test.mjs`, inwentarz `node.jsonl` z nazw testów) i krok 10 (`check-checks-module -NoDesktop` w 5.1 i 7, `cases.jsonl`). Bramka, `tools/coverage-map.json` i testy C# nie znają nazw `select-cdp-page-target-*` ani `selectPageTarget` (`git grep`), więc nowe nazwy nie wymagają zmian poza tymi plikami.
- Kontynuacja: plan 4.20 (`story-straznik-wywoania-siedmiu-przypadkow-edge-i-test-przeacznika-plan.md`): ten sam plik `.ps1`, wzór edycji ASCII/CRLF, czasy bramki (ok. 1179 s), `CASE PASS` 200 w biegu `-NoDesktop`. Plan 4.15 (Refactor sweep) N2: test zgodności odrzucony jako „nie sprzątanie”, różnica na `null` — ten ticket to zamyka.

## Tasks & Acceptance

**Execution:**
- [x] `tools/fixtures/cdp-targets.json` -- nowy plik: 17 wierszy jak w Always, pole `comment` -- jedna tabela (verify 1, 3).
- [x] `tools/cdp.mjs` -- `null`/`undefined` jako pusta lista, elementy `null` poza liczbą; komentarz `:51-55` -- jedna odpowiedź dla `null`, D13 (verify 3, 4).
- [x] `tools/cdp.test.mjs` -- testy `:557-581` zastąpione testami z tabeli, test `the shape`, test tylko JS -- verify 1.
- [x] `tools/check-checks-module.ps1` -- przypadki `:1874-1914` z tabeli, przypadek `select-cdp-page-target-table`, `-from-json` zostaje; pomoc `:92-94` i komentarz -- verify 1.
- [x] `tools/MediaStation.Checks.psm1` -- komentarz `:1126-1130` nazywa tabelę -- verify 4.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-jedna-tabela-przypadkow-wyboru-celu-strony-dla-cdp-mjs-i-mod-plan.md` (ten plan) -- zapis komend, kodów wyjścia, commitu, czasów, logów, biegów mutacji i bramki w `## Verification` -- verify 2, 5.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `node --test tools/cdp.test.mjs`, then kod 0, 0 nieudanych, a wyjście ma test `selectPageTarget table: <name>` dla każdego z 17 wierszy i test `selectPageTarget table: the shape`.
- Given ta sama gałąź, when biegnie `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `pwsh`, then w obu kod 0, 17 linii `CASE PASS select-cdp-page-target-<name>` (nazwy z tabeli), `CASE PASS select-cdp-page-target-table`, `CASE PASS select-cdp-page-target-from-json`, 0 `CASE FAIL`, 8 × `CASE SKIP …: -NoDesktop` i żaden inny `SKIP`.
- Given wiersz `the-type-has-a-case` zmieniony (`expect` → `upper`) razem z kodem JS (typ bez wielkości liter), when biegną oba testy, then JS kod 0, a PS kod 1 z `CASE FAIL select-cdp-page-target-the-type-has-a-case`; given ten sam wiersz zmieniony razem z kodem PS (`-ieq`), then PS kod 0, a JS kod 1 z czerwonym `selectPageTarget table: the-type-has-a-case`; po obu `git status --short` pusty.
- Given wiersz `refuses-null`, when go czytają obie strony, then obie dają błąd z `no page target among 0 targets (0 of type page)`, a w `cdp.test.mjs` nie ma już `null` w liście `must be an array`.
- Given gałąź z całą zmianą, when czyta się komentarz nad `selectPageTarget` w `tools/cdp.mjs` i komentarz w `Select-CdpPageTarget` w `tools/MediaStation.Checks.psm1`, then oba nazywają `tools/fixtures/cdp-targets.json`, odpowiedź dla `null` zgadza się z kodem, a słowa „ticket 6” w czasie przyszłym nie ma.
- Given gałąź z całą zmianą, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.21`, then `GATE PASS`, kod 0, `CHECKS … failed=0 … deferred=0`, `DOTNET … failed=0 skipped=0` (bramka biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, krok `dotnet-test`).

## Implementation Notes

- Etap dev, 2026-12-11, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Implementacja w tej sesji, bez subagenta.
- Pliki: `tools/fixtures/cdp-targets.json` (nowy, 17 wierszy), `tools/cdp.mjs`, `tools/cdp.test.mjs`, `tools/check-checks-module.ps1`, `tools/MediaStation.Checks.psm1` (tylko komentarz). Commit `e2a59c3a`; poprawki z przeglądu `b7245c1b`.
- Decyzja (2026-12-11 (auto), Dev 4.21): `cdp.test.mjs` czyta tabelę przy rejestracji testów w `try`, a test `the shape` czyta ją drugi raz bez `try`. Dzięki temu brak pliku albo zły JSON daje czerwony test `the shape`, nie błąd całego pliku testów.
- Decyzja (2026-12-11 (auto), Dev 4.21): przypadek PS `select-cdp-page-target-table` biegnie przed wierszami; wiersz o złej albo powtórzonej nazwie nie biegnie (druga linia `CASE` tej samej nazwy rzuca).
- Edycje plików CRLF: skrypt poza repo `%TEMP%\mediastation-briefs\4.21-edit-code.py`; biegi ujemne: `4.21-edit-mutations.ps1`.
- Niespodzianki: render skilla dał `[WinError 5]`, przeszedł przez `tools/render-skill-retry.py`. `powershell` (5.1) uruchomiony z `pwsh` dziedziczy `PSModulePath` i check pada na `Import-PowerShellDataFile` (log pierwszej próby biegu (d) nadpisany powtórką z Bash); to otoczenie harnessu, nie zmiana tego ticketu. Skopiowany ignorowany `_bmad/custom/config.user.toml` do worktree.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 19, false 1, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter) Tabela z poprawnym JSON bez `cases` albo z wierszem `null` psuje cały plik `cdp.test.mjs`, nie tylko `the shape` — prawda (bieg (f)), ale wynik jest nadal czerwony; taka tabela jest mało prawdopodobna, a poprawka dodaje strażnika.
  - `[low]` `[patch]` (blind-hunter) Test `the shape` w JS przyjmuje wiersz bez `name`, bo `String(undefined)` pasuje do wzoru — poprawione: `assert.match(row.name, …)` (`b7245c1b`, bieg (e) czerwony).
  - `[low]` `[reject]` (blind-hunter) Wiersz o nazwie `table` albo `from-json` daje drugą linię `CASE` i przerywa skrypt PS — wynik jest czerwony i głośny; nikt nie nazwie tak wiersza z własnej potrzeby; poprawka dodaje strażnika.
  - `[low]` `[patch]` (blind-hunter) Warunki kształtu różnią się: PS po cichu pomija wiersz `null` i przyjmuje `cases` jako jeden obiekt — wiersz `null` poprawiony (`b7245c1b`, bieg (f): `CASE FAIL …-table`); obiekt zamiast listy odrzucony: strona JS i tak jest czerwona.
  - `[low]` `[reject]` (blind-hunter) Brak walidacji obiektów celu (brak `webSocketDebuggerUrl` daje `$null -ceq $null`), prefiksu `refuses-` i unikalności `id` — intent-contract każe porównać z wartością celu z wiersza, wszystkie wiersze mają te pola; walidacja to nowa złożoność.
  - `[low]` `[reject]` (blind-hunter) Tabela nie ma wierszy na wielkość liter URL, na `about:blank#x` ani na dwie strony `about:blank` — prawda; żadna z dawnych tabel ich nie miała, Edge podaje `about:blank` małymi literami, a intent-contract ustala zbiór 17 wierszy.
  - `[low]` `[reject]` (blind-hunter) Funkcje nadal różnią się dla `type` jako tablicy i dla listy zagnieżdżonej — `/json/list` nie daje takich wejść; dziedzina tabeli to `null` albo tablica obiektów i `null` (Design Notes).
  - `[low]` `[reject]` (blind-hunter) `tools/cdp.d.mts` nie opisuje `null` — prawda; żaden typowany wywołujący nie podaje `null`, a intent-contract wyłącza typy ze zmian.
  - `[low]` `[reject]` (edge-case-hunter) Brak `cases` albo wiersz `null` psuje cały plik testów JS — jak pierwszy wiersz.
  - `[low]` `[reject]` (edge-case-hunter) Wiersz `table` albo `from-json` przerywa skrypt PS — jak wiersz o tych nazwach wyżej.
  - `[low]` `[patch]` (edge-case-hunter) Wiersz bez `name` przechodzi w JS — poprawione jak wyżej.
  - `[low]` `[patch]` (edge-case-hunter) PS pomija wiersz `null` albo opakowuje pojedynczy obiekt — wiersz `null` poprawiony; obiekt odrzucony jak wyżej.
  - `[low]` `[patch]` (edge-case-hunter) Obietnica „te same warunki kształtu” nie jest dokładna (brak `name`, wiersze `null`, liczbowy `expect`) — brak `name` i wiersze `null` poprawione; liczbowy `expect` przy tekstowym `id` odrzucony: test JS jest wtedy czerwony.
  - `[low]` `[reject]` (intent-alignment) Zgodność jest przypięta tylko tam, gdzie jest wiersz — prawda, to granica tabeli przypadków; verify (2) mówi o zmianie wiersza i jest spełnione.
  - `[low]` `[patch]` (intent-alignment) Warunki kształtu różnią się na źle zbudowanych tabelach — wiersz `null` poprawiony; reszta odrzucona jak wyżej.
  - `[low]` `[reject]` (intent-alignment) Brak kontroli prefiksu, formy `webSocketDebuggerUrl`, unikalności `id` i liczby 17 wierszy — lista kształtu w intent-contract ich nie wymaga; dane je spełniają.
  - `[low]` `[reject]` (intent-alignment) Test tylko JS dla `undefined` ma własny tekst błędu zamiast tekstu z wiersza `refuses-null` — zmiana tekstu daje czerwień, nie cichy błąd.
  - `[false]` `[reject]` (intent-alignment) Odporność na element `null` kończy się na selektorze (`web/page/edge/harness.ts:485` czyta `target.type`) — `/json/list` Edge nie daje elementów `null`, a linia jest w pętli z `catch`.
  - `[low]` `[reject]` (intent-alignment) `cdp.d.mts` nadal typuje `readonly CdpTarget[]` — jak wyżej.
  - `[low]` `[reject]` (intent-alignment) Tabela nie obejmuje starego filtru DW-409 w `Start-CheckBrowser` i narzędziach — intent wyłącza to wprost; wpis istnieje (DW-468, dawniej `DW-NEW-retro-kontrakt-2`).

## Design Notes

- Decision (2026-12-11 (auto), Plan 4.21): `null` to pusta lista w obu językach; błąd `no page target among 0 targets (0 of type page)`. Powód: `return` funkcji PowerShella rozwija pustą tablicę z `ConvertFrom-Json` do niczego (sprawdzone na ALDER w 5.1 i 7: `function f { $p = '[]' | ConvertFrom-Json; return $p }` daje `$null`), więc pusta lista `/json/list` z `Get-LiveEdgeTargets` (`check-checks-module.ps1:329-335`) albo `Get-CdpJson` (`MediaStation.Checks.psm1:1114-1123`) dochodzi do `Select-CdpPageTarget` jako `$null`; PS nie odróżni tych dwóch wejść, a komunikat „must be an array” dla pustej listy byłby fałszywy. W JS zmiana dotyka tylko komunikatu (oba wejścia dają błąd), a jedyny wywołujący (`cdp.mjs:443`) łapie błąd i ponawia.
- Decision (2026-12-11 (auto), Plan 4.21): element `null` w liście nie jest celem i nie wchodzi do liczby celów (dziś: PS go odrzuca, JS liczy). To ta sama rozbieżność dla `null`, tylko o poziom niżej; tabela ma dla niej dwa wiersze.
- Decision (2026-12-11 (auto), Plan 4.21): dziedzina tabeli to `null` albo tablica obiektów i `null`. Wejścia, których PS nie wyrazi (string, pojedynczy obiekt, liczba: `[object[]]` robi z nich listę jednego elementu; `undefined`), zostają testem tylko JS z komentarzem. Przypadek PS `-from-json` (wiązanie parametru w 5.1) zostaje przypadkiem tylko PS.
- Decision (2026-12-11 (auto), Plan 4.21): nazwy przypadków PS z nazw wierszy; dawne `select-cdp-page-target-refuses-<x>` i `-<x>` zostają, nowe dochodzą. Liczba `CASE PASS` w biegu `-NoDesktop` rośnie z 200 do 206 (13 przypadków → 17 wierszy + `-table` + `-from-json`). Bramka nie liczy przypadków ani testów `node`, więc nic tam się nie zmienia (powód odrzucenia w 4.15 N2 tu nie obowiązuje).
- Decision (2026-12-11 (auto), Plan 4.21): próba ujemna z verify (2) to jednorazowy bieg dev na plikach roboczych (wzór: 4.20 AC 2), nie stały przypadek. Stały dowód to to, że obie strony czytają ten sam plik.
- Szkic początku funkcji JS (szczegóły należą do dev):
  ```js
  if (targets === null || targets === undefined) targets = [];
  if (!Array.isArray(targets)) throw new Error(`cdp: the list of targets must be an array (got ${typeof targets})`);
  const all = targets.filter((target) => target !== null && target !== undefined);
  const pages = all.filter((target) => target.type === 'page');
  ```

## Verification

**Środowisko (dla etapu dev; z briefu, ALDER):**
- Powłoki agentów mają `__COMPAT_LAYER=DetectorsAppHealth`; headless `msedge` wtedy kończy się kodem 0. Usuń zmienną w TEJ SAMEJ komendzie, która uruchamia `run-gates.ps1`, `test:edge`, `node --test` albo przypadki Edge: PowerShell `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; ...`, Bash `unset __COMPAT_LAYER; ...`.
- `npm test` i `test:edge` wymagają najpierw `npm run contracts` (w `web/`).
- `tickets.py find` pada w nowym worktree: użyj `uv run tools/tickets-sync.py --project-root . find _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless 4.21`.
- Bramka trwa ok. 1160–1180 s (dłużej pod obciążeniem): uruchom ją w tle z limitem co najmniej 45 min i najwyżej dwa razy. `FAIL gate-mutex` albo `gate-logdir` to could-not-run: uruchom ponownie z nowym `-Ref` (np. `4.21-b`), bez wpisu DW.
- Każdy pełny bieg testów (`dotnet test`, `npm test`, bramka): całe wyjście do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.21-dev-test-<k>.log`; ścieżkę, kod wyjścia, commit i nazwę każdego czerwonego testu zapisz w planie. Przekierowanie wyjścia bramki przez `cmd /c` (w 4.20 przekierowanie w PowerShellu dało pusty plik).
- Nowy wpis w `deferred-work.md` dostaje `DW-NEW-4.21-<k>` (k od 1); bez wpisu DW-410.

**Commands:**
- `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; node --test tools/cdp.test.mjs` -- expected: AC 1.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (ze zdjętym `__COMPAT_LAYER`) -- expected: AC 2; zapisać czas i liczby `CASE PASS`/`SKIP`/`FAIL` (baza poniżej).
- Mutacje (po commicie kodu; skrypt edycji poza repo; potem `git restore tools/`): (a) tabela + JS, (b) tabela + PS, jak w AC 3; po każdej `node --test tools/cdp.test.mjs` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`; (c) tabela usunięta: oba biegi czerwone jak w macierzy -- expected: AC 3; `git status --short` pusty.
- Po biegach z Edge: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` -- expected: `0`.
- Zakres i bajty: `git diff --stat c237ae5a1013cd2d00c411cbe61059e4e50373bd` -- expected: tylko 5 plików z Tasks i ten plan; `git ls-files --eol` dla zmienionych plików `i/lf`; pliki ASCII bez BOM.
- Bramka: `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; cmd /c "pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.21 > C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.21-dev-test-<k>.log 2>&1"` -- expected: AC 6; zapisać czasy kroków `selftests` i `check-checks-module [5.1]`/`[7]` i sumę kroków (baza 4.20: ok. 1179 s).

**Record (plan, ALDER: `COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, Windows 11 Home; 2026-12-11; commit `c237ae5a1013cd2d00c411cbe61059e4e50373bd`, stan bazowy bez zmian kodu; `__COMPAT_LAYER` zdjęte w tej samej komendzie; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `node --test tools/cdp.test.mjs`: kod 0, 2,8 s; 57 testów, 57 pass, 0 fail, 0 skipped; `4.21-plan-test-1.log`. Brak czerwonych testów.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (5.1): kod 0, 78,0 s; 200 `CASE PASS` (w tym 13 `select-cdp-page-target-*`), 8 `CASE SKIP` (wszystkie `-NoDesktop`), 0 `CASE FAIL`; `NODESKTOP excluded=8`, `DEFERRED excluded=0`; `4.21-plan-test-2.log`. Brak czerwonych testów.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (7): kod 0, 72,7 s; te same liczby; `4.21-plan-test-3.log`. Brak czerwonych testów.
- Po biegach z Edge: 0 procesów `msedge.exe` z `check-fetch-live-`.
- `dotnet test` i bramka: nie uruchomione w etapie plan (kod bez zmian; pełny bieg należy do dev).
- Oczekiwane po zmianie: `node --test` 57 − 3 + 19 = 73 testy; `CASE PASS` w biegu `-NoDesktop` 200 − 13 + 19 = 206.

**Record (dev, ALDER, 2026-12-11; `__COMPAT_LAYER` zdjęte w tej samej komendzie; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Commit `e2a59c3a8f102bd88bde263bade4de09b5bcfbfa` (biegi tuż przed commitem, na tej samej treści):
  - `node --test tools/cdp.test.mjs`: kod 0; 73 testy, 73 pass; `4.21-dev-pre-node.log`.
  - `check-checks-module.ps1 -NoDesktop` w 5.1: kod 0, 78 s; 206 `CASE PASS` (19 `select-cdp-page-target-*`), 8 `SKIP`, 0 `FAIL`; `4.21-dev-pre-powershell.log`. W 7: kod 0, 68 s; te same liczby; `4.21-dev-pre-pwsh.log`.
  - Biegi ujemne (a)–(d) i bramka 1: te same wyniki co niżej dla (a)–(c); (d) zły JSON w 5.1: kod 1, `CASE FAIL select-cdp-page-target-table`, 188 `PASS`, skrypt doszedł do końca (`4.21-dev-mut-d-ps.log`).
  - Bramka 1: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.21` przez `cmd /c`, kod 0, `GATE PASS`, `4.21-dev-test-1.log`; 2001 s z czekaniem na `Local\MediaStation.Gate` (inny bieg), suma kroków ok. 1368 s.
- Commit `b7245c1b5b28bb05662eac443868832432e15afd` (po poprawkach z przeglądu; dowód ostateczny):
  - `node --test tools/cdp.test.mjs`: kod 0; 73/73, w tym 17 testów wierszy, `the shape` i test tylko JS; `4.21-dev-patch-node.log` (bieg tuż przed commitem, ta sama treść).
  - `powershell … -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 70 s; 206 `CASE PASS`, 8 `SKIP` (wszystkie `-NoDesktop`), 0 `FAIL`; `NODESKTOP excluded=8`, `DEFERRED excluded=0`; `4.21-dev-patch-powershell.log`. `pwsh …`: kod 0, 63 s; te same liczby; `4.21-dev-patch-pwsh.log`.
  - Po biegach z Edge: 0 procesów `msedge.exe` z `check-fetch-live-`.
  - Biegi ujemne (logi `4.21-dev-mut-<x>-node.log` i `-ps.log`; po każdym `git status --short` pusty):
    - (a) tabela + JS: node kod 0 (73/73); `pwsh` kod 1, `CASE FAIL select-cdp-page-target-the-type-has-a-case`.
    - (b) tabela + PS: `pwsh` kod 0 (206 `PASS`); node kod 1, czerwony `selectPageTarget table: the-type-has-a-case`.
    - (c) tabela usunięta: node kod 1, czerwony `selectPageTarget table: the shape`; `pwsh` kod 1, `CASE FAIL select-cdp-page-target-table`, skrypt doszedł do końca.
    - (e) wiersz bez `name`: node kod 1 (`the shape`); `pwsh` kod 1 (`…-table`).
    - (f) wiersz `null`: node kod 1 (błąd całego pliku `tools\cdp.test.mjs`); `pwsh` kod 1 (`…-table`).
  - Bramka 2: ta sama komenda, kod 0, 1368 s, `GATE PASS`; `DOTNET passed=6377 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `EDGE version=158.0.4370.61`; `MAP covered=18 live-only=252 gap=15`; `4.21-dev-test-2.log`. Kroki: `selftests` 524,2 s, `check-checks-module` 72,9 s [5.1] i 61,5 s [7] (po 206 `PASS`, 0 `FAIL`), `dotnet-test` 191,3 s, `npm-test-edge` 149,4 s; suma kroków ok. 1363 s (baza 4.20: ok. 1179 s).
  - Pełne wyjścia testów z bramki 2: `dotnet test` `4.21-dev-test-3.log` (6377, 0 failed), `npm test` `4.21-dev-test-4.log` (2477 passed), `npm run test:edge` `4.21-dev-test-5.log` (107 passed). Czerwonych testów i kroków w obu bramkach brak (logi kroków bramki 1 nadpisała bramka 2).
  - Zakres i bajty: `git diff --stat c237ae5a` ma 5 plików z Tasks i ten plan; wszystkie `i/lf`, bez BOM, w dodanych liniach tylko ASCII.

**Live (not-applicable: live checks off):**
- Przypadki pulpitu `check-checks-module.ps1` (bieg bez `-NoDesktop`): `not-applicable`, powód `live checks off`. Headless Edge w 7 przypadkach Edge to L4 na profilu tymczasowym, nie żywy check (AD-18, AD-19).
- Żywy wybór celu w `Start-CheckBrowser` i w checkach `tools/check-*` (Edge z oknem): `not-applicable`, powód `live checks off`; ticket ich nie zmienia.
- Bramka na UM760: `not-applicable`, powód `live checks off` (odbiór epiki przez użytkownika).

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `c237ae5a1013cd2d00c411cbe61059e4e50373bd`, 2026-12-11.

- Plan sprawdzony wobec standardu „Ready for Development”: każde zadanie ma plik i akcję; kolejność: tabela, kod JS, test JS, przypadki PS, komentarz modułu, zapis; AC w Given/When/Then na kodach wyjścia, liniach `CASE` i nazwach testów; bez TBD. Jedna naprawa: AC 5 dostał nazwy funkcji zamiast zakresów linii, zadanie zapisu dostało ścieżkę planu.
- Źródło sprawdzone wobec retro (R2, D7, D13): `cdp.mjs:51-62` (komentarz z „ticket 6”, `must be an array` dla `null`), `MediaStation.Checks.psm1:1125-1143` (`null` = 0 celów), tabele `cdp.test.mjs:557-581` i `check-checks-module.ps1:1874-1914`. Linie z retro przesunęły się po 4.20 (`:1765-1810` → `:1874-1914`).
- Decyzja `(auto)` o `null`: pusta lista w obu językach (Design Notes); zmienia się kod JS, kod PS nie.
- Testy bazowe: `node --test tools/cdp.test.mjs` kod 0 (57/57); `check-checks-module.ps1 -NoDesktop` kod 0 w 5.1 (78,0 s) i 7 (72,7 s), 200 `CASE PASS`, 8 `SKIP` `-NoDesktop`, 0 `FAIL`; logi `4.21-plan-test-1.log` do `-3.log`. Kod produktu bez zmian.
- `tickets.py find`: przez `tools/tickets-sync.py` z folderem epiki. Render skilla przeszedł za pierwszym razem.
- `followup_review_recommended: false`. `warnings`: brak. `deferred`: brak. Nowych wpisów DW: brak.

### Etap dev (2026-12-11, ALDER)

Status: built.

- Zmiana: reguła wyboru celu strony ma jedną tabelę przypadków dla `selectPageTarget` i `Select-CdpPageTarget`. `null` i `undefined` to w JS pusta lista, a element `null` nie jest celem. Kod PowerShella bez zmian.
- Pliki:
  - `tools/fixtures/cdp-targets.json` — nowa tabela, 17 wierszy.
  - `tools/cdp.mjs` — odpowiedź dla `null` i nowy komentarz.
  - `tools/cdp.test.mjs` — testy z tabeli, `the shape`, test tylko JS.
  - `tools/check-checks-module.ps1` — przypadki z tabeli, `select-cdp-page-target-table`, pomoc.
  - `tools/MediaStation.Checks.psm1` — komentarz.
- Przegląd (`thorough`: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 20 ustaleń, 19 `low`, 1 `false`. Poprawione 2 wpisy `low` (wiersz bez `name` w JS; wiersz `null` w PS). Odroczone: 0. Odrzucone ustalenia z powodem: `## Review Triage Log`.
- Dodatkowy przegląd: `false`. Poprawione wpisy wg werdyktu: high 0, medium 0, low 2.
- Weryfikacja: AC 1–6 spełnione na `b7245c1b`; komendy, kody i logi w `## Verification`. Pozycje żywe: `not-applicable`, powód `live checks off`.
- Ryzyka resztkowe: zgodność obu funkcji jest sprawdzana tylko na wierszach tabeli (brak np. wielkości liter w URL i dwóch stron `about:blank`). Tabela bez `cases` albo z wierszem `null` daje w JS błąd całego pliku testów. Suma kroków bramki wzrosła z ok. 1179 s (4.20) do 1363–1368 s; wzrost jest w wielu krokach (`dotnet-test`, `selftests`, `npm-test-edge`, `check-checks-module`), a biegi `check-checks-module` poza bramką nie są wolniejsze niż baza z etapu plan. Prawdopodobnie obciążenie maszyny; nie zbadane.
