---
title: 'Kopia zalogowanego profilu nie zostaje w %TEMP%, a sonda OSK odmawia bez skryptu biegu'
type: bugfix
ticket: '56'
created: '2026-12-24'
status: built
baseline_revision: '2f64e16168ea04921439aa18ede569495389a898'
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
deferred:
  - summary: >-
      DW-NEW-backlog-56-1: sondy ręczne (netflix-bar-, netflix-panel-, netflix-dump-) też zostawiają kopię zalogowanego profilu po zabiciu procesu.
    evidence: |-
      startSession w tools/netflix-probe-common.mjs i tools/netflix-dump-screens.mjs usuwają kopię tylko na końcu biegu. Sprzątanie z backlog-56 dotyczy tylko ms-service-profile-*.
    location: >-
      tools/netflix-probe-common.mjs:310, tools/netflix-dump-screens.mjs:187
    severity: medium
  - summary: >-
      DW-NEW-backlog-56-2: delete env.__COMPAT_LAYER z rozróżnieniem wielkości liter zostaje w dwóch sondach Node.
    evidence: |-
      tools/netflix-probe-common.mjs i tools/netflix-dump-screens.mjs kopiują process.env i usuwają tylko nazwę pisaną wielkimi literami.
    location: >-
      tools/netflix-probe-common.mjs:314, tools/netflix-dump-screens.mjs:206
    severity: low
  - summary: >-
      AD-19 jest nieaktualne po backlog-56: trzy kopie reguły __COMPAT_LAYER (DW-475 otwarty), lista plików, które importują cdp.mjs, i brak reguły sprzątania kopii.
    evidence: |-
      architecture-mediastation.md, AD-19 (ok. l. 1070 i 1086). Tekst architektury jest poza zakresem tego builda; właściciel bmad-agent-architect, zgłoszone w handoffie pod Open.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1086
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06, BUG-07

**Problem:** Gdy skrypt biegu zabija sondę, `close()` z `openServiceProfile` nie biegnie i kopia profilu z ciasteczkami sesji zostaje w `%TEMP%\ms-service-profile-*` na zawsze (DW-545). Sonda `tools/osk-overlay-probe/run.mjs` otwiera kopię profilu Netflix bez odmowy `not-under-runner` i ma stary filtr celu (DW-516), a reguła `__COMPAT_LAYER` ma w Node kopie, z których jedna rozróżnia wielkość liter (DW-475).

**Approach:** `openServiceProfile` usuwa stare własne kopie, zanim zrobi nową i zanim wystartuje Edge. Nazwa kopii niesie pid właściciela, więc kopia w użyciu i kopia w trakcie tworzenia są rozpoznane bez okna czasowego. Sonda OSK bierze odmowę, regułę locka i wybór celu ze wspólnych modułów, a `cdp.mjs`, sonda OSK i harness L3 mają jedną funkcję środowiska.

## Boundaries & Constraints

**Always:**
- Sprzątanie dotyka tylko prawdziwych katalogów o nazwie własnej kopii, bezpośrednio w `tempRoot ?? tmpdir()`. W razie wątpliwości kopia zostaje.
- Sprzątanie nigdy nie rzuca wyjątku do wywołującego. Wynik i log mają tylko liczby: bez ścieżek, nazw kopii i danych z profilu.
- Testy pracują na katalogach tymczasowych i atrapach. Każdy test podaje `tempRoot`; żaden nie czyta ani nie sprząta prawdziwego `%TEMP%`. Żaden test nie startuje Edge z oknem i nie kopiuje profilu Netflix.
- Odmowa sondy OSK jest pierwszym warunkiem wejścia, także z `--skip-netflix`.

**Never:**
- Zmiana trybów, `ACCOUNT_READ_COMMANDS` albo reguły dozwolonych ścieżek (AD-19); obsługa sygnałów (decyzja ticketu); nowa opcja publiczna `openServiceProfile`.
- Kopie reguły `__COMPAT_LAYER` w PowerShell; stary filtr celu w checkach PowerShell (backlog-59); limity skryptu biegu.
- Zmiana `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs`, `tools/service-profile.mjs`, `tools/coverage-map.json`, plików innych buildów z briefu, architektury albo AGENTS.md.
- Żywy check, `tools/live-run.ps1` bez `-SelfTest`/`-ShowPlan`, start sondy OSK bez atrapy procesów, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | kopia po zabitym biegu | `ms-service-profile-<martwy pid>-<6 znaków>` z plikami | katalogu nie ma w chwili wywołania `spawn`; `staleCopies` = `{ removed: 1, left: 0 }` | — |
| BUG-01 | kopia ze starą nazwą | `ms-service-profile-<6 znaków>`, `mtime` sprzed 2 h | usunięta jak wyżej | — |
| BUG-02 | żywy właściciel | nazwa z pid żywego procesu, bez `lockfile` | kopia i jej pliki bez zmian; nie liczy się do `left` | — |
| BUG-02 | kopia w trakcie tworzenia | drugie `openServiceProfile` biegnie wewnątrz `launcher.copy` pierwszego | pierwsza kopia zostaje, oba otwarcia się udają | — |
| BUG-02 | Edge trzyma kopię | martwy pid, `lockfile` otwarty przez inny proces bez współdzielenia zapisu | kopia bez zmian; nie liczy się do `left` | każdy błąd otwarcia inny niż `ENOENT` znaczy „w użyciu” |
| BUG-02 | świeża kopia ze starą nazwą | `ms-service-profile-<6 znaków>`, `mtime` teraz | zostaje | — |
| BUG-03 | obce wpisy | katalogi `ms-service-profile-old`, `ms-service-profile-1-abcdef-x`, `inne-ms-service-profile-abcdef`, `osk-overlay-probe-abcdef`; plik o nazwie własnej kopii; wszystkie z `mtime` sprzed 2 h | wszystkie zostają | — |
| BUG-03 | dowiązanie | junction o nazwie własnej kopii (martwy pid) do katalogu z plikiem; druga junction wewnątrz starej kopii | pierwsze dowiązanie i oba cele zostają; stara kopia znika | — |
| BUG-04 | system nie pozwala usunąć | stara kopia, której podkatalog jest katalogiem roboczym żywego procesu | sonda startuje; `staleCopies.left` = 1; jedna linia na stderr z liczbą | ponowienie: najwyżej 2 razy co 100 ms |
| BUG-04 | brak listy katalogu | `readdir` zwraca błąd | sprzątanie kończy się linią na stderr (test: `tempRoot`, którego nie ma); potem błąd daje dopiero `mkdtempSync` | bez wyjątku ze sprzątania |
| BUG-05 | sonda OSK bez skryptu biegu | brak `MS_FOREGROUND_LOCK_OWNER` i `--manual`; też z `--skip-netflix` | exit 2, stdout `{ "refused": true, "reason": "not-under-runner" }`, zero procesów, pusty katalog tymczasowy | — |
| BUG-05 | sonda OSK pod skryptem biegu albo z `--manual` | zmienna = pid z `foreground.lock`; albo `--manual` bez locka | przechodzi odmowę i lock, dochodzi do pierwszego procesu (atrapa) | — |
| BUG-06 | nazwa zmiennej w innej wielkości liter | `__COMPAT_LAYER`, `__Compat_Layer`, `__COMPAT_LAYER_X`, `X__COMPAT_LAYER` | dwie pierwsze znikają, dwie ostatnie zostają; wejście bez zmian | — |

</intent-contract>

## Code Map

Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home), Node v24.22.0, kod na `d4ef81dd`.

- `tools/cdp.mjs:376-476` -- `openServiceProfile`: walidacja (l. 377-380), `mkdtempSync(... 'ms-service-profile-')` (l. 384), `close()`/`shutdown` (l. 396-406), `delete env.__COMPAT_LAYER` (l. 412-413), wynik `{ cdp, profileDir, port, close }` (l. 471). Komentarz funkcji: l. 369-375; głowa modułu: l. 2 i 41-44.
- `tools/cdp.d.mts:100-109` -- `ServiceProfile` i `openServiceProfile`.
- `tools/cdp.test.mjs:1063-1098` -- `fakeLauncher`, `writePort`, `withFolders`, `readdirNames`, `withServer`: użyj ich. Wzór pełnego otwarcia: l. 1131-1171. Asercja `profileDir.startsWith(... 'ms-service-profile-')` (l. 1150) zostaje prawdziwa.
- `tools/osk-overlay-probe/run.mjs` -- `lockPath` l. 45, `lockHolder` l. 286-302, `refuse` l. 304-307, `pageTarget` l. 321-325 (stary filtr), warunki wejścia l. 656-664, środowisko l. 771-773, pętla celu l. 776-780 (wyjątek z `pageTarget` to następna próba). Ma kod na najwyższym poziomie: nie importuj jej w teście. Własny `Cdp` (DW-213) i własne sprzątanie `osk-overlay-probe-*` (l. 670-686) zostają.
- `tools/netflix-probe-common.mjs` (tylko odczyt) -- eksporty `runnerRefusal` (l. 237), `refuse` (l. 245, kształt `{ refused, reason }`, exit 2), `lockHolder` (l. 214, zna `MS_FOREGROUND_LOCK_OWNER`). Importuje `cdp.mjs`, więc `cdp.mjs` nie może importować jej.
- `tools/netflix-probe-common.test.mjs:553-566`, `:687-707` (tylko odczyt) -- wzór testu odmowy przez proces potomny i wzór testu źródła (`OWN_PAGE_FILTER`).
- `web/page/edge/harness.ts:31`, `:372-374` -- import z `tools/cdp.mjs` i własna kopia reguły.
- `web/page/edge/harness.edge.test.ts:290` (tylko odczyt) -- istniejący test środowiska z `__Compat_Layer`; musi zostać zielony.
- `tools/drift-probe-capture.mjs:434` (tylko odczyt) -- jedyny wywołujący; używa `session.cdp` i `session.close()`, więc nowe pole wyniku go nie zmienia. `tools/live-run/probe.ps1:69-70` pomija linie stderr przy odczycie JSON.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-468 (l. 5030), DW-475 (l. 5103), DW-516 (l. 5521), DW-545 (l. 5776). Wzór zamknięcia: `status: done RRRR-MM-DD` i linia `Update ...: zamknięte przez backlog-47 (...), commit <sha>` (l. 4942).

Pomiary planu (katalogi zastępcze, ALDER): `robocopy` nie przenosi czasu źródła na katalog główny kopii (`mtime` zostaje „teraz”); `Dirent.isDirectory()` jest fałszem dla junction; `rmSync` z `recursive` usuwa junction w środku i zostawia jej cel; `process.kill(pid, 0)` daje `ESRCH` dla martwego i `EPERM` dla cudzego procesu; katalog roboczy żywego procesu daje `rmSync` błąd `EPERM`; `lockfile` otwarty przez `[IO.File]::Open(..., 'ReadWrite', 'Read')` daje `openSync(..., 'r+')` błąd `EBUSY`. W `%TEMP%` nie ma dziś żadnej kopii `ms-service-profile-*`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/cdp.test.mjs` -- najpierw dodaj testy wierszy BUG-01 do BUG-06 z matrycy i uruchom je na starym kodzie; zapisz czerwone nazwy w Implementation Notes. Każdy test BUG-02 i BUG-03 ma obok także martwą kopię, która musi zniknąć: bez niej byłby zielony bez sprzątania. Nową funkcję czytaj przez `import * as`, żeby brak eksportu dał czerwony test, a nie błąd ładowania pliku. -- dowód czerwieni i zieleni
- [x] `tools/cdp.test.mjs` -- test odmowy sondy OSK: proces potomny `node --import <moduł data: z atrapą> run.mjs`, z `LOCALAPPDATA`, `TEMP` i `TMP` w katalogu testu (Design Notes, „Atrapa procesów”). -- na starym kodzie i przy przyszłej regresji nic się nie uruchomi, także gdy prototyp jest zbudowany
- [x] `tools/cdp.test.mjs` -- test źródła `osk-overlay-probe/run.mjs` i `web/page/edge/harness.ts`: `run.mjs` woła `selectPageTarget(` i nie ma własnego filtru celu; oba wołają `envWithoutCompatLayer(` i poza komentarzami nie mają nazwy `__COMPAT_LAYER`. -- BUG-06
- [x] `tools/cdp.mjs` -- eksport `envWithoutCompatLayer(env = process.env)`: nowy obiekt bez zmiennej, porównanie całej nazwy bez wielkości liter; użyj jej w `openServiceProfile`. -- BUG-06, DW-475
- [x] `tools/cdp.mjs` -- pid w nazwie kopii i prywatna funkcja sprzątania, wywołana po walidacji, a przed `mkdtempSync`; pole wyniku `staleCopies: { removed, left }`; linia stderr. Popraw komentarze głowy (l. 2, 41-44) i funkcji. -- BUG-01 do BUG-04, DW-545
- [x] `tools/cdp.d.mts` -- typ `envWithoutCompatLayer` (`Record<string, string | undefined>`, bez typów Node) i `staleCopies` w `ServiceProfile`, z opisem. -- typy dla harnessu
- [x] `tools/osk-overlay-probe/run.mjs` -- import `lockHolder`, `refuse`, `runnerRefusal` z `../netflix-probe-common.mjs` oraz `envWithoutCompatLayer`, `selectPageTarget` z `../cdp.mjs`; usuń własne `lockHolder`, `refuse`, `lockPath` i filtr; odmowa `runnerRefusal` przed lockiem. Popraw komentarz głowy (odmowa, `--manual` w poleceniu). -- BUG-05, BUG-06, DW-516
- [x] `web/page/edge/harness.ts` -- zastąp l. 372-373 wywołaniem `envWithoutCompatLayer()`. -- BUG-06
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-545, DW-516, DW-475; do DW-468 dodaj tylko linię `Update` (sonda OSK zrobiona, wpis zostaje `open`, właściciel backlog-59). Dodaj `DW-NEW-backlog-56-1` i `DW-NEW-backlog-56-2` (Design Notes, „Nowe wpisy”), a pierwszy także do `deferred` w tym planie. -- BUG-07

**Acceptance Criteria:**
- BUG-01: WHEN `openServiceProfile` startuje, the system shall usunąć każdą nieużywaną własną kopię przed wywołaniem `spawn`.
- BUG-02: WHILE właściciel kopii żyje albo Edge trzyma jej `lockfile`, the system shall zostawić tę kopię i jej pliki bez zmian.
- BUG-03: WHEN sprzątanie biegnie, the system shall zostawić każdy wpis, który nie jest katalogiem o nazwie własnej kopii, i cel każdego dowiązania.
- BUG-04: IF system nie pozwala usunąć kopii, THEN the system shall otworzyć sesję i podać liczbę takich kopii w `staleCopies.left` i na stderr, bez ścieżki i bez nazwy pliku.
- BUG-05: IF sonda OSK startuje bez skryptu biegu i bez `--manual`, THEN the system shall zakończyć się z kodem 2 i powodem `not-under-runner`, zanim powstanie proces albo katalog.
- BUG-06: The system shall mieć w `cdp.mjs`, `harness.ts` i sondzie OSK jedną funkcję środowiska Edge i jeden wybór celu `selectPageTarget`.
- BUG-07: WHEN ticket się kończy, the system shall mieć w DW-545, DW-516 i DW-475 `status: done` z datą oraz linię `Update` z maszyną, dowodem (test i commit) i odnośnikiem do backlog-56.

## Implementation Notes

Etap dev, 2026-12-24, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), Node v24.22.0. Commit kodu: `9df2bd2a40358dce4cd3e6bf322ed000af3b17f0`.

- Zmienione pliki: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `tools/osk-overlay-probe/run.mjs`, `web/page/edge/harness.ts`, `deferred-work.md`. Żaden plik innych buildów z briefu.
- Sprzątanie to prywatna funkcja `removeStaleCopies`. Błąd `statSync` albo znikający katalog znaczy „zostaje”.
- Sonda OSK: wspólne `refuse` daje kształt `{ refused, reason }` we wszystkich jej odmowach, nie tylko w nowej.
- Sonda OSK: `selectPageTarget` pomija też strony `edge://`, czego stary filtr nie robił.
- Poza matrycą: test BUG-05 sprawdza też, że lock innego właściciela dalej zatrzymuje sondę.
- Mutex `Local\MediaStation.Gate` był zajęty od ok. 03:34 do 03:50; w tym czasie żaden test nie biegł.
- Czerwone na starym kodzie (kopia `2f64e161` w katalogu tymczasowym z nowym plikiem testów; 92 testy, 77 zielonych, 15 czerwonych, każdy na swojej asercji): 2 razy `BUG-01`, 4 razy `BUG-02`, 2 razy `BUG-03`, 2 razy `BUG-04`, 3 razy `BUG-06`, 2 razy `BUG-05`. Nazwy: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-56-dev-red.log` (linie `not ok` 76 do 90).

### Zapis biegów (etap dev)

Logi: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

| Polecenie | Kod | Commit | Wynik, log |
|---|---|---|---|
| `node --check tools/osk-overlay-probe/run.mjs` | 0 | drzewo równe `9df2bd2a` | — |
| `node --test --test-reporter=tap <kopia 2f64e161>/tools/cdp.test.mjs` | 1 | `2f64e161` + nowe testy | 77 pass, 15 fail; `backlog-56-dev-red.log` |
| `node --test --test-reporter=tap tools/cdp.test.mjs` | 0 | drzewo równe `9df2bd2a` | 92 pass, 0 skipped, 0 todo; `backlog-56-dev-green.log` |
| `node --test --test-reporter=tap tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` | 0 | `9df2bd2a` | 138 pass; `backlog-56-dev-node-probes.log` |
| `npm run contracts` (`web/`) | 0 | `9df2bd2a` | `backlog-56-dev-contracts.log` |
| `npm run build:shell` (`web/`) | 0 | `9df2bd2a` | `backlog-56-dev-build-shell.log` |
| `npm run test:edge` (`web/`) | 0 | `9df2bd2a` | 9 plików, 112 pass, brak czerwonych; `backlog-56-dev-test-1.log` |
| `node --test --test-reporter=tap tools/l3-mutation.test.mjs` | 0 | `9df2bd2a` | 6 pass; `backlog-56-dev-l3-mutation.log` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests&Category!=Desktop"` | 0 | `9df2bd2a` | 29 pass, brak czerwonych; `backlog-56-dev-test-2.log` |

Po poprawkach z przeglądu (commit `aa3293ca14e9bb0faa770c9ac96b21c7eb98c83e`) wszystkie polecenia biegły jeszcze raz:

| Polecenie | Kod | Commit | Wynik, log |
|---|---|---|---|
| `node --check tools/osk-overlay-probe/run.mjs` | 0 | `aa3293ca` | — |
| `node --test --test-reporter=tap tools/cdp.test.mjs` | 0 | `aa3293ca` | 92 pass, 0 skipped, 0 todo; `backlog-56-dev-green-2.log` |
| `node --test --test-reporter=tap tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` | 0 | `aa3293ca` | 138 pass; `backlog-56-dev-node-probes-2.log` |
| `npm run contracts` (`web/`) | 0 | `aa3293ca` | `backlog-56-dev-contracts-2.log` |
| `npm run build:shell` (`web/`) | 0 | `aa3293ca` | `backlog-56-dev-build-shell-2.log` |
| `npm run test:edge` (`web/`) | 0 | `aa3293ca` | 9 plików, 112 pass, brak czerwonych; `backlog-56-dev-test-3.log` |
| `node --test --test-reporter=tap tools/l3-mutation.test.mjs` | 0 | `aa3293ca` | 6 pass; `backlog-56-dev-l3-mutation-2.log` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests&Category!=Desktop"` | 0 | `aa3293ca` | 29 pass, brak czerwonych; `backlog-56-dev-test-4.log` |
| `git diff --stat 2f64e161 HEAD` | 0 | `aa3293ca` | tylko pliki z listy zadań i ten plan |

Mutex bramki był zajęty drugi raz od ok. 04:00 do 04:26; w tym czasie żaden test nie biegł.

Bramka: gate not run: lead queues it. Punkty żywe: `not-applicable`, live checks off.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 23 findings — high 0, medium 2, low 15, false 6, maybe-false 0
- findings:
  - `[low]` `[defer]` blind 1: AD-19 w architekturze jest po zmianie nieaktualne — prawda; tekst architektury jest poza zakresem builda (brief), więc pozycja w `deferred` i punkt Open dla bmad-agent-architect.
  - `[low]` `[patch]` blind 2: `DW-NEW-backlog-56-1` pomija kopię `osk-overlay-probe-*` po zabiciu — prawda (usuwa ją tylko następny bieg sondy OSK); dopisane zdanie do wpisu w `deferred-work.md`.
  - `[low]` `[reject]` blind 3: kopia z martwym właścicielem i trzymanym `lockfile` jest pomijana bez komunikatu — prawda, ale wymaga śmierci samego Node przy żywym Edge; następne otwarcie po zamknięciu Edge ją usuwa; naprawa to nowe pole i nowy licznik.
  - `[false]` `[reject]` blind 4: nikt nie czyta `staleCopies`, więc wynik sondy nie ma liczby — BUG-04 dopuszcza „wynik albo log”; `removeStaleCopies` sam pisze linię z liczbą na stderr, który skrypt biegu zbiera z wyjściem narzędzia.
  - `[low]` `[reject]` blind 5: nieudane usunięcie kopii bez pid odświeża `mtime`, więc przez godzinę nikt jej nie próbuje — prawda, ale kopie bez pid robił tylko stary kod (na ALDER nie ma żadnej), pierwszy bieg liczy ją w `left`, a po godzinie jest próba; naprawa wymaga nowego stanu.
  - `[low]` `[reject]` blind 6: użyty ponownie pid trzyma kopię bez limitu czasu (i pid ponad int32) — prawda dla ponownego użycia pid: znane ograniczenie po bezpiecznej stronie (Design Notes, ryzyko ticketu); naprawa to odczyt czasu startu procesu. Pid ponad int32 nie powstaje: nazwę robi tylko `process.pid`.
  - `[low]` `[reject]` blind 7: sprzątanie biegnie dopiero po sprawdzeniu `edgePath` i `source` — prawda, ale jedyny wywołujący sam odmawia bez profilu przed `openServiceProfile` (`drift-probe-capture.mjs:405`), więc przesunięcie nic mu nie daje; plan chce sprzątania po walidacji.
  - `[low]` `[reject]` blind 8: sonda OSK trzyma własne kopie pomocników (`powershell`, `profileHeld`, kopia profilu) — duplikaty są sprzed tej zmiany (spike 8.1); przeniesienie to więcej niż poprawka, a sondy nikt dziś nie uruchamia.
  - `[low]` `[patch]` blind 9: komentarz w `cdp.mjs` mówi, że sondy `netflix-*` przejdą na helper w skończonej epice — poprawiony komentarz: sondy nie przeszły i ich kopie nie mają tego sprzątania.
  - `[low]` `[patch]` blind 10: `startHolder` w teście nie ma limitu czasu; brak testów gałęzi `EPERM` i drugiego biegu po nieudanym usunięciu — dodany `timeout: 60_000` procesu pomocniczego; dwóch testów nie dodano (`EPERM` wymaga cudzego procesu, drugi bieg jak blind 5).
  - `[low]` `[reject]` edge 1: martwy właściciel, którego pid ma teraz inny proces, także ten bieg — ta sama przyczyna i ta sama ocena co blind 6.
  - `[low]` `[reject]` edge 2: brak profilu albo Edge kończy otwarcie przed sprzątaniem — ta sama przyczyna i ta sama ocena co blind 7.
  - `[low]` `[patch]` edge 3: proces pomocniczy testu może wisieć bez limitu — ta sama poprawka co blind 10.
  - `[medium]` `[patch]` verification-gap 1: żaden test nie sprawdza domyślnego folderu tymczasowego, jedynej ścieżki produkcji — zamknięte w kodzie, bez nowego testu: `tempRoot = tmpdir()` jest wartością domyślną parametru, a sprzątanie i nowa kopia biorą to samo wiązanie, więc pokazana mutacja nie ma już postaci. Kontrakt planu wymaga, by każdy test podawał `tempRoot`.
  - `[medium]` `[defer]` intent 1: kopie `netflix-bar-`, `netflix-panel-`, `netflix-dump-` dalej zostają po zabiciu — sprzed tej zmiany, poza listą plików; `DW-NEW-backlog-56-1` i pozycja w `deferred`.
  - `[low]` `[patch]` intent 2: kopie `osk-overlay-probe-*` są poza nowym sprzątaniem — ta sama przyczyna co blind 2; to samo zdanie w `DW-NEW-backlog-56-1`.
  - `[low]` `[defer]` intent 3: dwie sondy dalej mają `delete env.__COMPAT_LAYER` — sprzed tej zmiany, poza listą plików; `DW-NEW-backlog-56-2` i pozycja w `deferred`.
  - `[false]` `[reject]` intent 4: są przypadki, w których nieużywana kopia zostaje (świeża bez pid, błąd `lockfile`, błąd odczytu) — wiersze matrycy tego chcą („w razie wątpliwości kopia zostaje”); `left` liczy z definicji tylko nieudane usunięcia; ponowne użycie pid ma wiersz blind 6.
  - `[false]` `[reject]` intent 5: liczby nie ma w wyniku sondy, po błędzie otwarcia i przy braku listy — linię pisze samo sprzątanie przed otwarciem, więc jest też po błędzie; bez listy nie ma czego liczyć; BUG-04 dopuszcza log.
  - `[false]` `[reject]` intent 6: odmowy sondy OSK mają inny kształt, a lock właściciela biegu jej nie blokuje — oba to decyzje planu (Design Notes, „Odmowa sondy OSK”); w `tools/` nikt nie czyta `notApplicable` z odmowy.
  - `[low]` `[reject]` intent 7: `run.mjs` i `harness.ts` dla BUG-06 sprawdza tylko tekst źródła — zachowanie harnessu sprawdza `harness.edge.test.ts` (środowisko Edge, zielony w `test:edge`), wybór celu ma testy w `cdp.test.mjs`; test zachowania sondy OSK wymaga atrapy PowerShella i Edge.
  - `[false]` `[reject]` intent 8: pełna bramka nie biegła — nie jest wadą kodu; brief: bramkę uruchamia Backlog Lead.
  - `[false]` `[reject]` intent 9: plik planu nie jest w diffie audytora — uwaga o planie, nie o kodzie.

## Design Notes

**Reguła „nieużywana” (2026-12-24 (auto)).** Nowa kopia ma nazwę `ms-service-profile-<pid>-<6 znaków>` (prefiks dla `mkdtempSync`), więc właściciel jest znany od chwili powstania katalogu. Plik znacznika miałby okno między `mkdtemp` a zapisem.

```js
const COPY_NAME = /^ms-service-profile-(?:([1-9]\d{0,9})-)?[A-Za-z0-9]{6}$/;
// used = lockfile held || (pid known ? owner alive : mtime younger than 1 h)
```

- Właściciel jest martwy tylko przy `ESRCH`; każdy inny wynik `process.kill(pid, 0)` znaczy „żyje”.
- Kopia bez pid pochodzi ze starego kodu, także z innego checkoutu, w którym bieg może trwać. Granica 1 h: skrypt biegu daje sondzie najwyżej 30 min, a w czasie pracy Edge chroni ją `lockfile`.
- `lockfile` sprawdza też kopię, której właściciel zginął, a Edge żyje. Taka kopia zostaje do następnego startu.
- Znane ograniczenie: gdy system da pid martwego właściciela innemu procesowi, kopia zostaje do końca tego procesu. Ten błąd jest po bezpiecznej stronie.
- Mała kopia reguły `lockfile` w `cdp.mjs` jest świadoma: `profileHeld` leży w module, który importuje `cdp.mjs`, i dodatkowo woła PowerShell.

**Raport.** `left` liczy tylko kopie, których usunięcie się nie udało, a katalog dalej istnieje; kopie w użyciu nie są błędem. Linia stderr jest tylko przy `left > 0` albo przy braku listy, np. `cdp: 1 old copy of the service profile could not be removed from the temp folder`. Linia jest potrzebna, bo jedyny wywołujący nie zapisuje pola wyniku, a skrypt biegu zapisuje wyjście narzędzia.

**Odmowa sondy OSK (2026-12-24 (auto)).** Wspólne `refuse` daje kształt `{ refused, reason }` jak inne sondy; dawnego `notApplicable` w odmowie nikt nie czyta. Wspólny `lockHolder` jest konieczny: własna kopia nie zna `MS_FOREGROUND_LOCK_OWNER`, więc pod skryptem biegu sonda odmówiłaby na jego własnym locku.

**Atrapa procesów.** Atrapa sprawdzona na starym kodzie: exit 99 przy pierwszym `powershell.exe`, katalogi testu puste.

```js
import cp from 'node:child_process';
import { syncBuiltinESMExports } from 'node:module';
cp.spawn = cp.spawnSync = (command) => { process.stderr.write(`SPAWN ${command}\n`); process.exit(99); };
syncBuiltinESMExports();
```

**Nowe wpisy (poza zakresem plików ticketu, właściciel `backlog`).**
- `DW-NEW-backlog-56-1` (medium): sondy ręczne też zostawiają kopię zalogowanego profilu po zabiciu procesu: `startSession` w `tools/netflix-probe-common.mjs:310` (`netflix-bar-`, `netflix-panel-`) i `tools/netflix-dump-screens.mjs:187` (`netflix-dump-`). Naprawa: przejście na `openServiceProfile` albo to samo sprzątanie.
- `DW-NEW-backlog-56-2` (low): `delete env.__COMPAT_LAYER` z rozróżnieniem wielkości liter zostaje w `tools/netflix-probe-common.mjs:314` i `tools/netflix-dump-screens.mjs:206`. Naprawa: `envWithoutCompatLayer()`.

## Verification

Zapisz maszynę, polecenie, kod wyjścia i commit każdego biegu. Przed biegiem sprawdź, że nie trwa bramka (mutex `Local\MediaStation.Gate`).

**Commands:**
- `node --check tools/osk-overlay-probe/run.mjs` -- expected: exit 0
- `node --test tools/cdp.test.mjs` na nowych testach i starym kodzie -- expected: czerwone nowe testy BUG-01 do BUG-06, każdy na swojej asercji; stare testy zielone
- `node --test tools/cdp.test.mjs` po zmianie -- expected: exit 0, bez `skipped` i `todo`
- `node --test tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` -- expected: exit 0
- `npm run contracts`, potem `npm run build:shell` w `web/` (zawiera `typecheck` obu projektów) -- expected: exit 0
- `npm run test:edge` w `web/` (Edge `--headless=new` na fixture'ach) -- expected: exit 0
- `node --test tools/l3-mutation.test.mjs` -- expected: exit 0 (używa harnessu)
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests&Category!=Desktop"` -- expected: exit 0 (skan importów `tools/`)
- `git diff --stat` -- expected: tylko pliki z listy zadań i ten plan

**Bramka:** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- Bieg `tools/drift-probe-capture.mjs` pod skryptem biegu, zabity w środku; następny bieg usuwa kopię z `%TEMP%` przed startem Edge.
- `node tools/osk-overlay-probe/run.mjs --manual` na prawdziwym Edge: cel strony wybrany przez `selectPageTarget`, exit 0.

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`, przegląd `thorough`), 2026-12-24, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `2f64e16168ea04921439aa18ede569495389a898`.

**Zmiana:** `openServiceProfile` usuwa stare kopie profilu po zabitych biegach, zanim zrobi nową i zanim wystartuje Edge. Sonda OSK odmawia `not-under-runner` przed kopią profilu. Node ma jedną funkcję środowiska Edge i jeden wybór celu strony w tych trzech miejscach.

**Pliki:**
- `tools/cdp.mjs`: `envWithoutCompatLayer`, sprzątanie starych kopii, pid w nazwie kopii, pole `staleCopies`.
- `tools/cdp.d.mts`: typy obu nowości.
- `tools/cdp.test.mjs`: 15 nowych testów (BUG-01 do BUG-06).
- `tools/osk-overlay-probe/run.mjs`: odmowa AD-21, wspólne `lockHolder`, `refuse`, `selectPageTarget`, `envWithoutCompatLayer`.
- `web/page/edge/harness.ts`: wspólna funkcja środowiska.
- `deferred-work.md`: DW-545, DW-516, DW-475 `done`; linia `Update` w DW-468; nowe `DW-NEW-backlog-56-1` (medium) i `DW-NEW-backlog-56-2` (low).

**Kryteria:** BUG-01 do BUG-07 spełnione na katalogach zastępczych i atrapach.

**Przegląd:** 23 znaleziska z 4 soczewek; wiersze i powody odrzuceń są w `## Review Triage Log`.
- Poprawki (4 wpisy): 1 `medium` (domyślny folder tymczasowy bez testu: jedno wiązanie `tempRoot`), 3 `low` (komentarz w `cdp.mjs`, limit czasu procesu pomocniczego w teście, kopia sondy OSK w `DW-NEW-backlog-56-1`).
- Odłożone: `DW-NEW-backlog-56-1`, `DW-NEW-backlog-56-2`, nieaktualny tekst AD-19.
- Odrzucone: kopia z trzymanym `lockfile` bez komunikatu; `mtime` po nieudanym usunięciu; ponownie użyty pid; sprzątanie po sprawdzeniu `edgePath` i `source`; duplikaty w sondzie OSK; BUG-06 sprawdzany tekstem źródła; liczba poza wynikiem sondy; kształt odmowy; przypadki „w razie wątpliwości zostaje”; bramka; plik planu.

**Ponowny niezależny przegląd:** nie (`followup_review_recommended: false`): jedna poprawka `medium`, żadnej `high`.

**Weryfikacja:** zapis w `## Implementation Notes`. Na `aa3293ca` wszystkie polecenia planu zielone. Nowe testy były czerwone na starym kodzie (15 z 15). Gate not run: lead queues it. Żywe punkty: `not-applicable`, live checks off.

**Ryzyka:**
- Gdy system da pid martwego właściciela innemu procesowi, kopia zostaje do końca tego procesu.
- Sprzątanie biegnie tylko przy `openServiceProfile`, który dziś woła tylko sonda nocna.
- Sonda OSK na prawdziwym Edge nie biegła po zmianie.
