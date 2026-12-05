---
title: 'Literały transportu hosta w npm run contracts'
type: feature
ticket: '1'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'c0290e9e05bb0130d8d603db42bde1f770b34b8e'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev
Etap: plan (bmad-build-auto, `4.1 full. Halt after planning.`), maszyna ALDER, 2026-12-06. Plan spełnia standard Ready for Development; route `full` (pinned), risk `medium` (z ticketu, dochodzenie go nie podnosi). Bez biegów testów w tym etapie.
