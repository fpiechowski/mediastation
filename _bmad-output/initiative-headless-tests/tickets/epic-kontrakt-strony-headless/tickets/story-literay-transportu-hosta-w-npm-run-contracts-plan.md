---
title: 'Literały transportu hosta w npm run contracts'
type: feature
ticket: '1'
created: '2026-12-06'
status: built
baseline_revision: 'c0290e9e05bb0130d8d603db42bde1f770b34b8e'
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
      AGENTS.md "Web tests" names only `typecheck` as needing `npm run contracts` first; since 4.1 `npm test` needs it too.
    evidence: |-
      host-literals.test.ts imports the git-ignored web/contracts/host/host-literals.json, so `npm test` without `npm run contracts` fails on an unresolved import. The fix edits AGENTS.md, which the Process Lead owns.
    location: >-
      AGENTS.md (Web tests)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Harness L3 (ticket 3 i 4) musi wysyłać komunikaty host → page tym samym wyrażeniem transportu co host i wysyłać `Input.dispatchKeyEvent` tylko z części strony listy zaufanych klawiszy (AD-19). Dziś wyrażenie `deliver` jest zlepione w `BrowserHost.DeliverExpression`, a lista jest tylko w C#; `web/` nie ma żadnego z tych literałów.

**Approach:** Host dostaje dwie stałe (`DeliverPrefix`, `DeliverSuffix`), z których składa wyrażenie bez zmiany tekstu. Test w kategorii `SchemaExport` w `MediaStation.Core.Tests` zapisuje z tych stałych i z listy `TrustedKeys` plik `web/contracts/host/host-literals.json` (poza git). `web/contracts/host-literals.d.ts` daje typ dla `web/`. Test L1 sprawdza każdy rodzaj koperty.

## Boundaries & Constraints

**Always:**
- Tekst wyrażenia wysyłany przez hosta zostaje bajt w bajt taki sam: test `Deliver_expression_matches_the_fixture_shared_with_the_page_tests` i fixture `tools/fixtures/page-deliver-expression.txt` zostają bez zmian i zielone.
- Prefiks i sufiks mają jedno źródło w `src`: stałe w `BrowserHost.Transport.cs`. `DeliverExpression` i eksport czytają te stałe; żaden plik w `src/` nie ma drugiej kopii literału prefiksu.
- `trustedPageKeys` pochodzi z `BrowserHost.TrustedKeys` i z tych samych funkcji parametrów klawisza, których host używa przy wysyłce (`KeyDownParameters`, `KeyUpParameters`); nie zawiera klucza z `OskKeys`.
- Eksport pisze plik tylko przy zmianie treści (jak `ExportSchemas_…`), UTF-8 bez BOM, z `\n` na końcu, z kluczami w stałej kolejności (porządek `Ordinal`).
- Testy .NET tylko z `--filter "Category!=Desktop"`; nowe testy nie dostają cechy `Desktop`.

**Never:**
- Nie zmienia listy flag hosta (AD-1), zawartości `TrustedKeys` ani `OskKeys`, protokołu AD-7, wartości `PageProtocol.DeliverEventName`.
- Nie dodaje harnessu L3, `tools/cdp.mjs`, `vitest.edge.config.ts` ani kroku bramki (tickety 2, 3, 8). Nie zmienia `tools/run-gates.ps1`, `tools/coverage-map.json` ani wpisu DW-410.
- Nie dodaje `InternalsVisibleTo` do `MediaStation.App` ani publicznego API: `BrowserHost` jest już kompilowany do `MediaStation.Core.Tests` przez `<Compile Include>`, więc test widzi składowe `internal`.
- Nie dodaje pliku `host-literals.json` do git; nie generuje typu przez schemat w `web/contracts/schema/` (stara pętla `ExportSchemas_…` usuwa każdy `*.schema.json` spoza `ContractJson.ExportSchemas()`).
- Bez żywych checków, aplikacji i Edge.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Eksport | `npm run contracts` w `web/` (albo `dotnet test --project tests/MediaStation.Core.Tests --filter Category=SchemaExport`) | `web/contracts/host/host-literals.json` z `deliver.prefix`, `deliver.suffix`, `trustedPageKeys`; katalog powstaje, gdy go nie ma | Brak korzenia repo: wyjątek jak w `FindRepoRoot` |
| Eksport bez zmian | Plik ma już tę samą treść | Plik nie jest zapisany ponownie (czas modyfikacji bez zmiany) | — |
| Plik poza git | Po eksporcie | `git status --porcelain -- web/contracts/host` puste; `git check-ignore` trafia | — |
| Każda koperta | `SendAction`, `SendBack`, `SendPause`, `SendPrepareClose`, `SendOsk` na zdrowej sesji | `expression == DeliverPrefix + JsonSerializer.Serialize(tekst koperty) + DeliverSuffix`; koperta ma `type` `action`/`back`/`pause`/`prepareClose`/`osk` | — |
| Ujemny: kopia prefiksu | Kopia literału prefiksu w teście ze zmienionym znakiem | Funkcja sprawdzająca testu odrzuca prawdziwe wyrażenie hosta | — |
| Ujemny: OSK | `trustedPageKeys` z eksportu | Nie ma `Backspace` ani innego klucza `OskKeys`; klucze = `ArrowLeft`, `ArrowRight`, `Space` | — |
| Brak pliku w `web/` | `npm test` / `npm run typecheck` bez `npm run contracts` | Czerwień z brakiem `contracts/host/host-literals.json` (jak dziś brak typów `generated`) | Bramka ma `npm-contracts` przed `npm-build-shell`, `npm-typecheck`, `npm-test` |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:153-155` -- `DeliverExpression(string json)` skleja `"(()=>{const d={json:" + JsonSerializer.Serialize(json) + ",result:null};window.dispatchEvent(new CustomEvent('" + PageProtocol.DeliverEventName + "',{detail:d}));return d.result;})()"`. Tu wchodzą `internal const string DeliverPrefix` i `DeliverSuffix` (`PageProtocol.DeliverEventName` to `public const` w `src/MediaStation.Core/Contracts/PageMessages.cs:74`, więc sufiks może być stałą). `DeliverAsync` (l. 162) woła `DeliverExpression(envelope())` dla wszystkich pięciu kopert.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` -- `TrustedKeys` (Space, ArrowLeft, ArrowRight), `OskKeys` (Backspace), `private static KeyDownParameters`/`KeyUpParameters` (l. 96-108): zmienić na `internal`, bez zmiany ciała. Test `BrowserHostTests.Cdp.cs:587` pilnuje, że `Input.dispatchKeyEvent` jest tylko w tym pliku: nie przenosić `DispatchKeyMethod`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:79-91` -- linki `<Compile Include>` do `BrowserHost*.cs`; projekt testów jest jedynym miejscem eksportu (`npm run contracts:export` = `dotnet test --project ../tests/MediaStation.Core.Tests --filter Category=SchemaExport`; target `BuildWeb` w `src/MediaStation.App/MediaStation.App.csproj:87-91` woła ten sam filtr). `MediaStation.App.Tests` (net10.0-windows) nie jest w `contracts:export`: nie używać.
- `tests/MediaStation.Core.Tests/SchemaExportTests.cs` -- wzorzec eksportu: `[Trait("Category", "SchemaExport")]`, `FindRepoRoot()` (po `MediaStation.slnx`), zapis tylko przy zmianie, `UTF8Encoding(false)`. Nowy test idzie do tej klasy i używa `FindRepoRoot()`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs` -- `Harness`, `Started(h)`, `Evaluates(transport)`, `EnvelopeOf` (ma własną kopię `"(()=>{const d={json:"`; zostaje), `h.WaitLog("pageActionDelivered")`; plik bez zmian, nowy test L1 idzie do `BrowserHostTests.TransportLiterals.cs` i używa tych pomocników. Konstruktory komend: `SendPageAction(cmdId, appId, key, repeat, adoptionPending)`, `SendPageBack(cmdId, appId, adoptionPending)`, `SendPagePause(cmdId, appId, adoptionPending)`, `SendPagePrepareClose(...)` (`src/MediaStation.Core/Contracts/AppCommands.cs:77`), `SendPageOsk(cmdId, appId, active, adoptionPending)`. Nazwy wpisów logu: `pageActionDelivered`, `pageBackDelivered`, `pagePauseDelivered`, `pagePrepareCloseDelivered`, `pageOskDelivered`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.TrustedKeys.cs:61-75` -- obecne testy listy (nie zmieniać).
- `web/package.json` -- `contracts` = `contracts:export && contracts:generate`; nie wymaga zmiany. `web/scripts/contracts.mjs` -- generator typów ze schematów; nie dotyka `contracts/host/`.
- `web/tsconfig.json` -- `include: ["shell/src", "page", "contracts/generated"]`, bez `resolveJsonModule`, `types: ["vite/client"]` (bez `@types/node`).
- `web/vitest.config.ts` -- `include: ['shell/src/**/*.test.{ts,tsx}', 'page/**/*.test.ts']`; `server.fs.allow` ogranicza `?raw` spoza `web/`.
- `.gitignore:5-6` -- `web/contracts/generated/`, `web/contracts/schema/`: dopisać `web/contracts/host/`.
- `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs:34` -- strażnik czyta `.ts` w `web/` (bez `generated/`, `schema/`); nowe pliki `web/contracts/*.ts` nie mają miejsc konfiguracji, a `.json` nie jest czytany: bez zmiany.
- `tools/fixtures/page-deliver-expression.txt` -- wyrażenie hosta dla koperty `action` `t-1`; czytają je test C# i `web/page/runtime/bundle*.test.ts`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- dodać `internal const string DeliverPrefix = "(()=>{const d={json:";` i `internal const string DeliverSuffix = ",result:null};window.dispatchEvent(new CustomEvent('" + PageProtocol.DeliverEventName + "',{detail:d}));return d.result;})()";` z komentarzem (AD-7, AD-19: jedno źródło dla hosta i `host-literals.json`); `DeliverExpression` = `DeliverPrefix + JsonSerializer.Serialize(json) + DeliverSuffix` -- jedna stała, tekst bez zmiany.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` -- `KeyDownParameters` i `KeyUpParameters` z `private` na `internal` (komentarz: czyta je też eksport `host-literals.json`) -- eksport bierze parametry z kodu wysyłki, nie z kopii.
- [ ] `tests/MediaStation.Core.Tests/SchemaExportTests.cs` -- nowy `[Fact][Trait("Category", "SchemaExport")]` `ExportHostLiterals_zapisuje_literaly_transportu_do_web_contracts_host`: buduje `JsonObject` `{ deliver: { prefix, suffix }, trustedPageKeys: { <nazwa>: { keyDown: {...}, keyUp: {...} } } }` z `BrowserHost.DeliverPrefix`, `DeliverSuffix`, `TrustedKeys` (klucze posortowane `Ordinal`) i `KeyDownParameters`/`KeyUpParameters`; zapisuje `web/contracts/host/host-literals.json` (`WriteIndented`, zapis tylko przy zmianie, bez BOM, `\n` na końcu); potem czyta plik i sprawdza: dokładnie pola `deliver` i `trustedPageKeys`, `deliver` ma dokładnie `prefix` i `suffix` równe stałym, nazwy klawiszy = `TrustedKeys.Keys`, przecięcie z `OskKeys.Keys` puste -- eksport i przypadek (3).
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.TransportLiterals.cs` (nowy plik, `public partial class BrowserHostTests`; plik w katalogu projektu testów kompiluje się bez wpisu w csproj) -- (a) `[Theory]` po pięciu rodzajach koperty: `Started(h)`, wysłanie komendy, czekanie na wpis `page*Delivered`, jedno `Runtime.evaluate`; pomocnik `static bool IsHostTransport(string expression, string prefix, string suffix, out string envelope)` sprawdza `StartsWith(prefix)`, `EndsWith(suffix)`, że środek to literał stringu JSON, którego `JsonSerializer.Serialize(Deserialize<string>(środek)) == środek`; asercja: `true`, `type` koperty zgodny z rodzajem; (b) przypadek ujemny: kopia literału prefiksu w teście (`"(()=>{const d={json:"`) jest równa `DeliverPrefix`, a ta kopia ze zmienionym znakiem (np. `json :`) daje `IsHostTransport == false` na prawdziwym wyrażeniu; to samo dla sufiksu z inną nazwą zdarzenia; (c) test źródeł: w plikach `*.cs` pod `src/` literał `const d={json:` występuje dokładnie raz, w `BrowserHost.Transport.cs` (pomocnik `RepoRoot()` już jest w `BrowserHostTests`) -- przypadek (2).
- [ ] `.gitignore` -- dopisać `web/contracts/host/` obok `web/contracts/schema/` -- plik poza git, jak schematy (AD-16).
- [ ] `web/contracts/host-literals.d.ts` (śledzony) -- `export interface HostLiterals { deliver: { prefix: string; suffix: string }; trustedPageKeys: Record<string, TrustedKeyDispatch> }`, `TrustedKeyDispatch { keyDown: DispatchKeyParams; keyUp: DispatchKeyParams }`, `DispatchKeyParams { type: string; key: string; code: string; windowsVirtualKeyCode: number; nativeVirtualKeyCode: number; modifiers: number; text?: string; unmodifiedText?: string }`; komentarz po angielsku: źródło (test `SchemaExport`, `npm run contracts`), plik poza git, środek wyrażenia to literał stringu JS tekstu koperty (host: `System.Text.Json`; `JSON.stringify` daje ten sam string po stronie strony) -- typ dla harnessu L3.
- [ ] `web/contracts/host-literals.test.ts` -- test Vitest: `import hostLiterals from './host/host-literals.json'` przypisany do `const literals: HostLiterals` (tsc sprawdza zgodność JSON z `.d.ts`), `import expression from '../../tools/fixtures/page-deliver-expression.txt?raw'`; asercje: `expression.trim()` zaczyna się od `deliver.prefix` i kończy `deliver.suffix`, a środek po `JSON.parse` to koperta `action` `t-1`; klucze `trustedPageKeys` = `['ArrowLeft','ArrowRight','Space']`, bez `Backspace`; `Space.keyDown.text === ' '` -- sprawdza, że typ i plik `web/` zgadzają się z hostem.
- [ ] `web/tsconfig.json` -- `include` dostaje `"contracts/*.ts"` (bez rekurencji; `contracts/generated` zostaje), `compilerOptions.resolveJsonModule: true` -- typecheck testu i `.d.ts`.
- [ ] `web/vitest.config.ts` -- `test.include` dostaje `'contracts/*.test.ts'`; `server.fs.allow` dostaje `'../tools/fixtures'` (z komentarzem, jak istniejące wpisy).

**Acceptance Criteria:**
- Given czysty worktree bez `web/contracts/host/`, when w `web/` biegnie `npm run contracts`, then istnieje `web/contracts/host/host-literals.json` z `deliver.prefix`, `deliver.suffix` i `trustedPageKeys`, a `git status --porcelain` nie pokazuje pliku ani katalogu.
- Given host po zmianie, when biegnie `dotnet test --filter "Category!=Desktop"`, then `Deliver_expression_matches_the_fixture_shared_with_the_page_tests` jest zielony bez zmiany fixture'u, nowy test L1 jest zielony dla pięciu kopert, a jego przypadki ujemne (zmieniona kopia prefiksu, zmieniona kopia sufiksu) odrzucają wyrażenie hosta.
- Given `src/` po zmianie, when test źródeł liczy literał `const d={json:` w `src/**/*.cs`, then jest dokładnie jedno trafienie, w stałej `DeliverPrefix`.
- Given eksport, when test czyta `trustedPageKeys`, then klucze to dokładnie `ArrowLeft`, `ArrowRight`, `Space`, bez `Backspace`, a parametry `keyDown`/`keyUp` są takie, jakie host wysyła w `Input.dispatchKeyEvent`.
- Given `npm run contracts` po zmianie, when biegną `npm run typecheck` i `npm test`, then oba są zielone, a `host-literals.test.ts` jest w raporcie Vitest jako przechodzący.
- Given cała zmiana, when biegnie bramka `tools/run-gates.ps1 -Ref 4.1`, then ostatnia linia to `GATE PASS`.

## Implementation Notes

- 2026-12-06, dev (ALDER, Dev session): wdrożone zgodnie z Tasks. `BrowserHost.Transport.cs`: `DeliverPrefix` i `DeliverSuffix` (`internal const`), `DeliverExpression` = prefiks + `Serialize` + sufiks; tekst bez zmiany (fixture-test zielony). `BrowserHost.TrustedKeys.cs`: `KeyDownParameters` i `KeyUpParameters` `internal`. `SchemaExportTests.cs`: `ExportHostLiterals_zapisuje_literaly_transportu_do_web_contracts_host` (zapis `web/contracts/host/host-literals.json`; `JsonSerializerOptions.NewLine = "\n"`, żeby plik miał `\n` także na Windows). Nowy plik `BrowserHostTests.TransportLiterals.cs` (Theory po 5 kopertach, przypadek ujemny, test jednego źródła prefiksu w `src`). `.gitignore`, `web/contracts/host-literals.d.ts`, `web/contracts/host-literals.test.ts`, `web/tsconfig.json`, `web/vitest.config.ts`.
- Zaskoczenie: domyślny enkoder zapisuje `>` i `'` jako `>` i `'` w pliku JSON; po `JSON.parse` wartość jest ta sama (Design Notes przewidują to). Enkoder zostaje domyślny.
- Zaskoczenie: `dotnet test --report-trx` daje błąd handshake w tym projekcie (nie używać); wybór testów po nazwie: `--filter-method`.
- Po przeglądzie (3 poprawki, patrz Review Triage Log): `IsHostTransport` odrzuca literał `null`; asercja końca pliku i braku `\r` czyta plik z dysku; test Vitest przypina dokładne zbiory pól `keyDown`/`keyUp`.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 13, false 11, maybe-false 0 (cztery uwagi Intent Alignment są opisowe i dostały wiersze z werdyktem `false` albo `low`; routing: patch 3, defer 3, reject 18)
- findings:
  - Blind Hunter
    - `[false]` `[reject]` Test eksportu sprawdza plik względem własnego źródła — tak działa istniejący `ExportSchemas_…`; plik ma pochodzić z hosta, a test pilnuje BOM, `\n`, kolejności i parametrów klawiszy.
    - `[false]` `[reject]` Brak zmiany `package.json` — `contracts:export` już biegnie z filtrem `Category=SchemaExport`; `npm run contracts` zapisał plik (exit 0, plik istnieje).
    - `[low]` `[defer]` `typecheck`/`npm test` wymagają wcześniej `npm run contracts` — skutek znany z Design Notes; naprawa to zmiana AGENTS.md (reguła „Web tests” nazywa tylko `typecheck`), więc idzie do `deferred` i `Open`.
    - `[false]` `[reject]` Fixture nie pochodzi z hosta — `Deliver_expression_matches_the_fixture_shared_with_the_page_tests` porównuje fixture z `DeliverExpression`; test biegnie zielony.
    - `[low]` `[reject]` Test źródeł dotyczy tylko prefiksu i jest kruchy — ticket wymaga jednej kopii prefiksu; sufiks ma ten sam plik, a rozszerzenie (regex, skan sufiksu) to złożoność bez nazwanej szkody.
    - `[low]` `[reject]` `Assert.Equal(expression, DeliverExpression(envelopeText))` jest nadmiarowa — niegroźna, dodatkowo pilnuje, że `DeliverExpression` daje ten sam tekst.
    - `[false]` `[reject]` Sztywna lista kluczy `['ArrowLeft','ArrowRight','Space']` w teście TS — to zamierzony pin z planu (przypadek ujemny OSK i AD-1).
    - `[low]` `[reject]` Luźny typ `DispatchKeyParams` i polska nazwa testu — nazwę ustalił plan wzorem `ExportSchemas_zapisuje_…`; typ `string` jest dopuszczony, a dokładne zbiory pól przypina teraz test Vitest (patrz niżej).
    - `[false]` `[reject]` Nieczytelny JSON (`>`) — poprawny JSON, wartość identyczna; Design Notes każą zostawić domyślny enkoder.
  - Edge Case Hunter
    - `[low]` `[patch]` `IsHostTransport` przyjmuje literał `null` — poprawka: `literal != "null"` i `?? string.Empty`; dodany przypadek ujemny z `null`.
    - `[low]` `[reject]` Kopia prefiksu z innymi odstępami nie jest wykryta — wymaga regexu; nikt nie ma takiej kopii, a ticket wymaga dokładnego literału.
    - `[low]` `[patch]` Asercja `\n` na końcu sprawdza ciąg w pamięci, nie plik — poprawka: czyta `File.ReadAllText(path)`, sprawdza `\n` na końcu i brak `\r`.
    - `[low]` `[reject]` Pominięcie zapisu porównuje `ReadAllText`, które ukrywa BOM — następna asercja BOM pada, więc błąd nie ucieka.
    - `[low]` `[defer]` Brak `host-literals.json` w `npm test` daje mylący błąd — ten sam skutek co wyżej; wpis w `deferred` o AGENTS.md.
    - `[low]` `[reject]` Za krótki tekst fixture daje `SyntaxError` zamiast asercji — fixture jest śledzony i czytany też przez inne testy; zbędny strażnik.
    - `[false]` `[reject]` `Assert.Single` po wszystkich `Runtime.evaluate` jest kruche — te same wywołania robią istniejące testy (`Osk`, `Pause`, `Transport`); nowe testy biegły zielono po 5 kopertach.
  - Verification Gap
    - `[low]` `[patch]` Typ `.d.ts` sprawdzany w jedną stronę: `tsc` nie wykrywa dodatkowego pola w module JSON — poprawka: test Vitest przypina dokładne zbiory pól `keyDown`/`keyUp` dla trzech klawiszy.
    - `[low]` `[reject]` Przypadek ujemny sprawdza tylko pomocnik testu — tego chce plan (przypadek ujemny na kopii stałej w teście); część produktowa to test jednego źródła i fixture.
    - `[false]` `[reject]` Zmiana stałej przechodzi test L1 (obie strony ta sama stała) — łapie ją `Deliver_expression_matches_the_fixture_shared_with_the_page_tests` i fixture w `host-literals.test.ts`.
    - `[false]` `[reject]` Test źródeł skanuje tylko `*.cs` w `src` — tak mówi plan; ten sam literał w `tools/check-browserhost-adopt.ps1` ma inny ładunek i leży poza `src`.
  - Intent Alignment (opisowy, bez usterek)
    - `[false]` `[reject]` Gwarancja jednej stałej leży po stronie struktury, nie wartości — wartość pilnuje fixture (test C# i `host-literals.test.ts`).
    - `[false]` `[reject]` `trustedPageKeys` niesie parametry CDP, a nie same nazwy — Decision (2026-12-06 (auto), plan) w Design Notes; `KeyDownParameters`/`KeyUpParameters` `internal` jest w Tasks.
    - `[false]` `[reject]` Dodatkowa powierzchnia (`.d.ts`, test web, konfiguracje) — wszystko to są zadania planu, wynikają z ticketu („Typy dla `web/`”).
    - `[low]` `[defer]` `npm test`/`typecheck` zależą od `npm run contracts` — to samo co wyżej; bramka ma poprawną kolejność.

## Design Notes

- Decision (2026-12-06 (auto), plan): projekt eksportu to `MediaStation.Core.Tests`, nie `MediaStation.App.Tests`. Powód: `npm run contracts:export` i target `BuildWeb` już wołają `Category=SchemaExport` tylko w tym projekcie, a źródła `BrowserHost*.cs` są tam wkompilowane linkiem, więc składowe `internal` są w tym samym assembly. Bez `InternalsVisibleTo`, bez zmiany `package.json`.
- Decision (2026-12-06 (auto), plan): kształt `trustedPageKeys` to obiekt po nazwie klawisza z gotowymi parametrami `Input.dispatchKeyEvent` dla `keyDown` i `keyUp`, z funkcji wysyłki hosta. Ticket podaje tylko nazwę pola; sama lista nazw zmusiłaby harness do własnej kopii tabeli `key`/`code`/`vk`/`text`, czego AD-19 zabrania. Klient z ticketu 2 czyta nazwy przez `Object.keys`.
- Decision (2026-12-06 (auto), plan): typ dla `web/` to ręczny, śledzony `web/contracts/host-literals.d.ts`, a nie typ z generatora: generator czyta tylko `contracts/schema`, a pętla `ExportSchemas_…` usuwa obcy `*.schema.json`. Zgodność typu z plikiem sprawdza `tsc` przez import JSON w `host-literals.test.ts`.
- Skutek: `npm test` i `npm run typecheck` w `web/` wymagają teraz `npm run contracts` przed sobą (import JSON w czasie biegu). Bramka ma tę kolejność (`npm-contracts` przed `npm-build-shell`, `npm-typecheck`, `npm-test`), `BuildWeb` też (eksport przed `typecheck`). AGENTS.md mówi to dziś tylko o `typecheck` (Open w handoffie planu).
- Przykład treści (fragment):

```json
{
  "deliver": { "prefix": "(()=>{const d={json:", "suffix": ",result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result;})()" },
  "trustedPageKeys": {
    "ArrowLeft": { "keyDown": { "type": "rawKeyDown", "key": "ArrowLeft", "code": "ArrowLeft", "windowsVirtualKeyCode": 37, "nativeVirtualKeyCode": 37, "modifiers": 0 }, "keyUp": { "...": "..." } }
  }
}
```

(Domyślny enkoder `System.Text.Json` zapisuje `>` i `'` jako `>` i `'`; po `JSON.parse` wartość jest ta sama. Enkoder może zostać domyślny.)

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`), sprawdzona 2026-12-06 w sesji planu. Każde polecenie zapisać w planie z poleceniem jak uruchomione, kodem wyjścia i commitem; pełne wyjście biegów testów do pliku logu z briefu etapu i nazwa każdego czerwonego testu.

**Commands:**
- `npm ci` w `web/` (worktree nie ma `node_modules`) -- expected: exit 0.
- `npm run contracts` w `web/` -- expected: exit 0; `web/contracts/host/host-literals.json` istnieje z trzema polami.
- `git status --porcelain -- web/contracts/host` i `git check-ignore -v web/contracts/host/host-literals.json` -- expected: pierwsze puste, drugie trafia regułę `web/contracts/host/` z `.gitignore`.
- `dotnet test --filter "Category!=Desktop"` (w korzeniu, `MediaStation.slnx`) -- expected: exit 0, 0 failed, 0 skipped; nowe testy eksportu i L1 w wyniku.
- `npm run typecheck` w `web/` -- expected: exit 0.
- `npm test` w `web/` -- expected: exit 0; `contracts/host-literals.test.ts` przechodzi.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.1` (wyjście `*>` do `%TEMP%\mediastation-briefs\4.1-merge-gate.log`) -- expected: exit 0, ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: zmiana nie dotyczy działającej aplikacji ani Edge z oknem; host wysyła ten sam tekst (fixture). Gdyby była, `not-applicable`, powód `live checks off`.

**Wykonane polecenia (etap dev, ALDER, 2026-12-06).** Każde polecenie biegło na HEAD `e55eef6cef8b5b590fba548893b4f737fd6a6c18` z drzewem roboczym tego ticketu (zmiany jeszcze bez commita dev; commit dev zawiera dokładnie to drzewo). Biegi 1–2 przed przeglądem, 3–4 i bramka po 3 poprawkach z przeglądu. Logi w `%TEMP%\mediastation-briefs\`.

| # | Polecenie | Kod | Wynik | Log |
|---|-----------|-----|-------|-----|
| 1 | `npm ci` w `web/` | 0 | ok | `4.1-dev-npmci.log` |
| 2 | `npm run contracts` w `web/` (przed i po poprawkach) | 0 | `web/contracts/host/host-literals.json` z `deliver.prefix`, `deliver.suffix`, `trustedPageKeys` (`ArrowLeft`, `ArrowRight`, `Space`) | `4.1-dev-contracts-1.log`, `-2.log` |
| 3 | `git status --porcelain -- web/contracts/host` i `git check-ignore -v web/contracts/host/host-literals.json` | 0 | pierwsze puste; drugie trafia `.gitignore:7:web/contracts/host/` | (wyjście w sesji) |
| 4 | `dotnet test --filter "Category!=Desktop"` (przed poprawkami) | 0 | 6295 passed, 0 failed, 0 skipped; test-1 | `4.1-dev-test-1.log` |
| 5 | `dotnet test --project tests/MediaStation.Core.Tests --filter-method …` (9 nowych i fixture-test) | 0 | 9 passed: eksport, fixture, 5 kopert, przypadek ujemny, jedno źródło | (wyjście w sesji) |
| 6 | `npm run typecheck` w `web/` (przed poprawkami) | 0 | ok | `4.1-dev-typecheck.log` |
| 7 | `npm test` w `web/` (przed poprawkami) | 0 | 63 plików, 2456 testów passed; test-2 | `4.1-dev-test-2.log` |
| 8 | `dotnet test --filter "Category!=Desktop"` (po poprawkach) | 0 | 6295 passed, 0 failed, 0 skipped; test-3 | `4.1-dev-test-3.log` |
| 9 | `npm run typecheck` (po poprawkach) | 0 | ok | `4.1-dev-typecheck-2.log` |
| 10 | `npm test` (po poprawkach) | 0 | 63 plików, 2457 testów passed; `contracts/host-literals.test.ts` 4 testy passed; test-4 | `4.1-dev-test-4.log` |
| 11 | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.1` | 0 | ostatnia linia `GATE PASS`; `DOTNET passed=6295 failed=0 skipped=0`, `CHECKS runs=14 failed=0 deferred=14` | `4.1-merge-gate.log` |

Czerwone testy: brak w żadnym biegu. Bramka czekała na mutex (inna sesja trzymała własny bieg), potem przeszła. Uwaga do liczb: Vitest ma 2457 testów, a linia `RUNNER vitest` 2456, bo inwentarz grupuje po nazwie, a `page/runtime/runtime.test.ts` ma starą parę testów o tej samej nazwie (`PageRuntime: transport i handler action zdarzenie {} nic nie robi i nie rzuca`); to nie jest zmiana tego ticketu.

Czas kroków bramki (ALDER): `npm-contracts` 3,8 s, `npm-test` 18,0 s, `dotnet-test` 142,8 s. Ticket nie dodaje kroku bramki.

**Live (not-applicable: live checks off):** brak pozycji żywych; zmiana nie dotyczy działającej aplikacji ani Edge z oknem. Wszystkie pozycje `not-applicable`, powód `live checks off` (etap weryfikacji też wyłączony: `verification stage off`).

## Auto Run Result

Status: built
Etap: dev (bmad-build-auto, `4.1 full`), maszyna ALDER, 2026-12-06.

**Zmiana.** Host ma stałe `BrowserHost.DeliverPrefix` i `DeliverSuffix`; `DeliverExpression` składa z nich ten sam tekst co przedtem (fixture-test zielony bez zmiany fixture'u). `KeyDownParameters` i `KeyUpParameters` są `internal`. Test `SchemaExport` `ExportHostLiterals_…` zapisuje `web/contracts/host/host-literals.json` (poza git) z `deliver` i `trustedPageKeys` (parametry CDP `keyDown`/`keyUp` z kodu wysyłki hosta, bez `OskKeys`). `web/contracts/host-literals.d.ts` daje typ; `host-literals.test.ts` sprawdza zgodność pliku z typem i z fixture'em hosta.

**Pliki.**
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` — stałe `DeliverPrefix`, `DeliverSuffix`; `DeliverExpression` z nich.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` — `KeyDownParameters`, `KeyUpParameters` `internal`.
- `tests/MediaStation.Core.Tests/SchemaExportTests.cs` — test eksportu `host-literals.json`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.TransportLiterals.cs` (nowy) — test L1 dla 5 kopert, przypadek ujemny (kopia prefiksu i sufiksu, `null`, obiekt), test jednego źródła prefiksu w `src`.
- `.gitignore` — `web/contracts/host/`.
- `web/contracts/host-literals.d.ts` (nowy), `web/contracts/host-literals.test.ts` (nowy), `web/tsconfig.json` (`resolveJsonModule`, `contracts/*.ts`), `web/vitest.config.ts` (`contracts/*.test.ts`, `../tools/fixtures`).
- plan (ten plik).

**Przegląd (thorough, 4 soczewki).** 24 uwagi, 0 high, 0 medium. Poprawki (patch) 3, wszystkie low: `IsHostTransport` odrzuca `null`; asercja końca pliku i braku `\r` czyta plik z dysku; test Vitest przypina dokładne zbiory pól `keyDown`/`keyUp`. Odroczone (defer) 3 uwagi jednego tematu → 1 wpis w `deferred`: AGENTS.md „Web tests” nazywa tylko `typecheck`, a `npm test` też wymaga wcześniej `npm run contracts`. Odrzucone 18, każda z powodem w Review Triage Log.

**Follow-up review recommended:** `false` (żaden patch nie był high, żadne dwa nie były medium; poprawki low, z testami po nich).

**Decyzje (auto) z planu zachowane:** projekt eksportu `MediaStation.Core.Tests`; `trustedPageKeys` jako obiekt po nazwie z parametrami CDP; ręczny `.d.ts`. Brak nowych wpisów DW (`DW-NEW-4.1-*`).

**Ryzyka resztkowe.** `npm test` i `npm run typecheck` w `web/` wymagają `npm run contracts` przed sobą (bramka i `BuildWeb` mają tę kolejność); AGENTS.md mówi to tylko o `typecheck` (Open w handoffie). Brak żywych checków (off).
