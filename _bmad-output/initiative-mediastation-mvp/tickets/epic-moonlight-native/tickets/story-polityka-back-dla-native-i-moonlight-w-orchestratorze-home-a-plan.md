---
title: 'Polityka back dla native i moonlight w Orchestratorze: home albo klawisz VK'
type: 'feature'
ticket: '2'
created: '2026-11-24'
status: 'built'
baseline_revision: '8ba451ac3484674f44949c5a3bdbc45c28e62e49'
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

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24.

<intent-contract>

## Intent

**Problem:** Back w trybie `app` z aplikacją `moonlight` albo `native` na pierwszym planie jest połykany przez hook (tabela AD-8), ale Orchestrator nic z nim nie robi: `BackPolicy.OnPress` zna tylko `web`, a pole `back` wpisu (`home` | `key:<nazwa>`) nie jest nigdzie czytane. Walidacja przepuszcza dowolną nazwę klawisza (`key:Foo`).

**Approach:** Jeden parser polityki `back` w Core (`home` albo `key:<nazwa>` z jawnej tabeli nazw → VK), używany przez walidację configu i przez Orchestrator. `BackPolicy.OnPress` rozstrzyga też `moonlight`/`native`: `home` → ta sama sekwencja co Home z pilota (AD-5) plus Action `home` dla Shell, `key:<VK>` → jedna komenda `SendKey{cmdId, vk}` (istniejąca pompa wstrzykuje ją ze znacznikiem `dwExtraInfo`, więc hook jej nie zamienia w Action). Nowy wpis logu `backPolicyApplied`. Kontrola `tools/check-native-tracer.ps1` dostaje krok Back na kafelku Notatnika.

## Boundaries & Constraints

**Always:**
- Tabela nazw klawiszy (decyzja 2026-11-24 (auto)): `Escape` = `0x1B`, `Backspace` = `0x08`, `BrowserBack` = `0xA6`; nazwy dokładnie tak zapisane (porównanie `Ordinal`, jak `home`, którego `Home` jest dziś odrzucane). Nowa nazwa to nowy wiersz tabeli, bez zmian w Orchestratorze.
- Domyślne polityki AD-11 zostają w rekordach `MoonlightApp.Back` (`key:Escape`) i `NativeApp.Back` (`home`); konsumenci ich nie powtarzają.
- Sekwencja `home` z Back jest tym samym kodem co wyjście Back w `web` i Home z pierwszego planu: `NextTransitionId` + `LeaveForeground` (dla moonlight/native: wyciszenie, minimalizacja przy znanym `hwnd`, `ShowShell`, routing `shell`), snapshot ze stanem `Background`, Action `home` (z fazą i źródłem naciśnięcia Back) do Shell, żeby zamknąć otwarte AppMenu.
- `key:<VK>`: dokładnie jedna `SendKey`, bez snapshotu, bez `SetInputRouting`, bez Actions i bez zmiany stanu aplikacji.
- Back niczego nie wysyła, gdy żadna aplikacja nie jest `Foreground` w trybie `app` (w tym `Starting`, `Stopping`, `Background`) — dzisiejsza ścieżka `OnAction` zostaje; w trybie `shell` Back idzie jak dotąd jako Action do Shell.
- Kod, komentarze, nazwy testów i wpisy logu po angielsku; komunikaty walidacji w stylu sąsiednich reguł (po polsku).

**Never:**
- Nie zmieniać `SendKey`, `KeyInjectionPump`, `KeyInjector`, `InputPolicy`, `GamepadPolicy` ani kontraktów Core (`Messages.cs`, `AppCommands.cs`); kombinacja Home z pada działa już w każdym wierszu (`GamepadPolicyTests.Home_combo_gives_exactly_one_action_per_full_composition`).
- Nie ruszać ścieżki `web` (AD-7: `SendPageBack`, termin 500 ms, `backResolved`) poza przekazaniem nowego argumentu do `BackPolicy.OnPress`.
- Bez `MoonlightHost` (wpis 3, 10.3) i bez zmian w hostach.
- Kontrola Notatnika nie pisze do okna, nie zamyka cudzych kart i nie używa `taskkill` (zasady 10.1).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Native `home` | `plex` (`back` domyślne) `Foreground`, tryb `app`, Back `press` | komendy jak Home: `MuteProcessTree`, `MinimizeWindow(hwnd)`, `ShowShell`, `SetInputRouting(shell)`; snapshot `Background`; Action `home`; `BackApplied(plex, home)` | — |
| Moonlight `key:Escape` | `moonlight-pc` (`back` domyślne) `Foreground`, Back `press` | jedna `SendKey(cmdId, 0x1B)`; brak snapshotu, routingu i Actions; stan `Foreground`; `BackApplied(moonlight-pc, key, 0x1B, cmdId)` | — |
| Odwrócone polityki | moonlight `back: home`; native `back: key:Backspace` | odpowiednio sekwencja Home; `SendKey(0x08)` | — |
| Inne fazy | Back `long` / `repeat` w moonlight/native | nic | — |
| Starting / Stopping / Background | aplikacja nie jest `Foreground` | żadnej komendy (w trybie `shell` tylko Action `back` do Shell, jak dziś) | — |
| OSK otwarta | tryb `osk` nad native | jak dziś: Back zamyka OSK, bez `SendKey` i bez Home | — |
| Home z pada | `Action(Home, source: Gamepad)` w moonlight/native `Foreground` | sekwencja Home jak z pilota | — |
| Nieznana nazwa | `back: "key:Foo"` | `ConfigError` `$.apps[i].back`, komunikat z listą dozwolonych nazw | ekran błędu |
| Zły format | `escape`, `key:`, `Home`, `""` | jak dziś: „„home” albo „key:<nazwa>”” | ekran błędu |
| Własny klawisz | `SendKey` wraca z hooka ze `InjectionMarker.MediaStation` w trybie `app` + moonlight | przechodzi bez Action i bez połknięcia (brak pętli) | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/BackPolicy.cs` -- reguła Back bez stanu; `OnPress(AppType, long? waiting)` daje dziś `SendToPage` tylko dla `web`. Dochodzi parametr parsowanej polityki i decyzja `SendKey`; `ExitToHome` dla `home`. Komentarz klasy już zapowiada te gałęzie.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:42-47,86-98,126-144,215-222` -- `OnAction` woła `OnBackPress` tylko dla `Foreground` w trybie `app` (więc `Starting`/`Stopping` są już wyłączone); `OnBackPress` (gałąź web), `ExitBackToHome(PendingBack…)` (wyjście web), `LeaveForeground` (wspólne z Home; dla nie-web `HideCommands`). Wyjście Back bez `PendingBack` wydziel z `ExitBackToHome` jako jeden helper (transitionId + `LeaveForeground` + Action `home` z `press`), nie kopię.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:16-56,322-329,334-…` -- `OrchestratorResult` (dodać `BackApplied? BackApplied { get; init; }` obok `BackResolved`), `Describe(AppEntry)` (dodać parsowaną politykę back; `web` → `null`), `AppState` (nowa właściwość polityki back z konstruktora).
- `src/MediaStation.Core/Config/AppsConfig.cs:74-96` -- `MoonlightApp.Back = "key:Escape"`, `NativeApp.Back = "home"` (domyślne AD-11): bez zmian.
- `src/MediaStation.Core/Config/ConfigValidation.cs:212,334-345` -- regex `BackPolicy` i `CheckBack`: zostaje komunikat formatu; po poprawnym formacie nieznana nazwa daje nowy błąd z parsera. Uwaga: pole regexu nazywa się `BackPolicy` jak klasa w `Core.Orchestrator`; nowy typ parsera nazwij inaczej (np. `BackAction`), żeby nie mnożyć kolizji.
- `src/MediaStation.Core/Input/InputCalibration.cs:28` -- `EscapeVirtualKey = 0x1B`; tabela nazw może go użyć.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:386-405` -- wzór wpisu `backResolved`; obok dodać `backPolicyApplied {appId, policy: home|key, vk?, cmdId?}` (info). Klucze bez wartości pomijaj jawnie (jak `errorCode` w `LogActionSink`), bo `JsonLinesLog` zapisuje `null`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs:151` -- `SendKey` → `IKeyInjectionPort` już jest; `KeyInjectionPump` loguje `keyInjection {cmdId}` / `keyInjectionFailed`.
- `src/MediaStation.Core/Input/InputPolicy.cs:459-475` -- `ShouldSwallow`: Back połykany w `app` + moonlight/native (test `App_with_moonlight_or_native_swallows_back_home_and_keyboard`); `InjectionMarker.IsOurs` na linii 203.
- `tests/MediaStation.Core.Tests/OrchestratorBackTests.cs:97-113` -- `Back_in_native_does_nothing_as_before` i `Back_in_moonlight_does_nothing_as_before` przestają być prawdą: zastąpić nowymi przypadkami. Rig: `Press`, `AssertNothing`, `AssertHomeSequence` (ten jest dla web: `SendPagePause` na początku), `Exit_is_the_same_sequence_as_the_home_key` jako wzór porównania z Home.
- `tests/MediaStation.Core.Tests/OrchestratorTestSupport.cs` -- `TwoApps` (netflix + plex), `WebAndMoonlight`, `WebMoonlightAndNative`, `Started*`, `Foreground(orchestrator, appId, hwnd)`.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs:87-100,140-152,680-701` -- domyślne `back` z wpisu bez pola są już sprawdzone (`key:Escape`, `home`); `Back_must_be_home_or_key`, `Native_back_is_validated_too`. Przypadek w linii 142 (`"back": "key:Escape"` dla native) zostaje poprawny.
- `tests/MediaStation.Core.Tests/InputPolicyTests.Source.cs:280-325` -- wzór testów znacznika (`Down(vk, t, extraInfo: InjectionMarker.MediaStation)`).
- `tools/check-native-tracer.ps1` -- kontrola 10.1 (N1–N4, Notatnik na własnym pliku, `Send-Key`, `Get-Since`, `Wait-State`, `Save-Evidence`); `tools/samples/config/input.json:24` mapuje `0x1B` na `back` dla klawiatury.
- `docs/` nie opisuje pola `back`; jedynym opisem jest AD-11 i komentarze rekordów.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Config/BackAction.cs` -- nowy `public sealed record BackAction(int? Vk)` (`null` = `home`; `IsHome`), `static readonly BackAction Home`, `static IReadOnlyDictionary<string,int> KeyNames` (Escape, Backspace, BrowserBack, `StringComparer.Ordinal`), `static bool TryParse(string? value, out BackAction? action)` i `Parse` (rzuca `InvalidOperationException` przy wartości niezwalidowanej) -- jeden parser dla walidacji i Orchestratora.
- [ ] `src/MediaStation.Core/Config/ConfigValidation.cs` -- `CheckBack`: po poprawnym formacie, gdy `TryParse` zawodzi, `errors.Add(backPath, $"klawisz {Quote(name)} nie jest znany (dozwolone: Escape, Backspace, BrowserBack)")` (lista z `KeyNames`) -- nieznany VK odrzuca walidacja.
- [ ] `src/MediaStation.Core/Orchestrator/BackPolicy.cs` -- `BackDecision.SendKey`; `OnPress(AppType type, BackAction? policy, long? waiting)`: `web` jak dziś; `moonlight`/`native`: `policy.IsHome` → `ExitToHome`, inaczej `SendKey`; brak polityki → `Ignore`. Zaktualizować komentarze.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `BackApplied(string AppId, BackAction Policy, long? CmdId)` + `OrchestratorResult.BackApplied`; `Describe` zwraca też `BackAction?` (`BackAction.Parse(moonlight.Back)` / `native.Back`, `web` → `null`); `AppState.Back`.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- `OnBackPress`: `SendKey` → `new OrchestratorResult([new SendKey(NextCmdId(), vk)], null) { BackApplied = … }`; `ExitToHome` bez czekania → wspólny helper wyjścia (wydzielony z `ExitBackToHome`) z `BackApplied`; poprawić `<summary>` `OnAction`/`OnBackPress` (AD-8, wiersz `app` + moonlight/native).
- [ ] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- wpis `backPolicyApplied` (info) z `appId`, `policy` (`home`|`key`), dla `key` także `vk` i `cmdId` -- ślad decyzji dla E2E i odbioru.
- [ ] `tests/MediaStation.Core.Tests/BackActionTests.cs` -- `TryParse`: `home`, `key:Escape` → 0x1B, `key:Backspace` → 0x08, `key:BrowserBack` → 0xA6; odrzuca `key:Foo`, `key:escape`, `Home`, `null`, `""`.
- [ ] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- `key:Foo` i `key:escape` dają jeden błąd `$.apps[0].back` z listą nazw (moonlight i native); `key:Backspace`/`key:BrowserBack` przechodzą.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorBackTests.cs` -- zamienić dwa testy „does nothing as before” na wiersze macierzy I/O: native `home` = te same typy komend co Home tego samego stanu (porównanie jak w `Exit_is_the_same_sequence_as_the_home_key`), snapshot `Background`, Action `home` z `Source` naciśnięcia, `BackApplied`; moonlight `key:Escape` = jedna `SendKey` z `Vk` 0x1B, bez snapshotu/Actions, stan dalej `Foreground`, a następne Back wysyła kolejną `SendKey` z nowym `cmdId`; odwrócone polityki (config z `MoonlightApp { Back = "home" }` i `NativeApp { Back = "key:Backspace" }`); fazy `long`/`repeat`; `Starting` (po `LaunchApp` bez okna) i `Stopping` (po `CloseApp` z `Background`) bez komend i bez `SendKey`; Home z `ActionSource.Gamepad` w moonlight i native daje sekwencję Home; po wyjściu `home` strzałki idą do Shell; OSK otwarta nad native: Back zamyka OSK bez `SendKey`.
- [ ] `tests/MediaStation.Core.Tests/InputPolicyTests.Source.cs` -- Escape (0x1B) ze znacznikiem `InjectionMarker.MediaStation` w `app` + moonlight i + native: brak połknięcia i brak Action (pętla `SendKey` zamknięta).
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` (obok testów `backResolved`, ok. linia 120, ten sam rig `log.Entries` + `WaitFor`) -- wpis `backPolicyApplied` z `policy: key`, `vk: 27`, `cmdId` i z `policy: home` bez kluczy `vk`/`cmdId`.
- [ ] `tools/check-native-tracer.ps1` -- nowy krok **N2b Back** między N2 a N3: bez `Set-Front` (Notatnik ma zostać na wierzchu) `Send-Key -Vk 0x1B` (`back` urządzenia `*` w `input.json`, sample i config UM760 są zgodne; tak jak 0x24 dla Home w N3; hook połyka go nad oknem zarządzanym, więc Notatnik go nie dostaje); oczekiwane wpisy od znacznika: `action {kind: back}`, `backPolicyApplied {appId, policy: home}`, `appStateChanged` `foreground>background`, brak `keyInjection`; powłoka na pierwszym planie, okno Notatnika istnieje i jest zminimalizowane (`IsIconic`, dopisać do `Add-Type`); zrzut `n2b-back.png`. Potem **N2c**: OK na kafelku (`Send-ShellKey 0x0D`) → `background>foreground`, okno Notatnika na wierzchu, nadal jedno `appWindowAttached`/`appLaunch`. N3 i N4 bez zmian. Zaktualizować `.DESCRIPTION` (opis kroków, ticket 10.2) i komunikat PASS -- E2E polityki `home` na zastępniku Plexa.

**Acceptance Criteria:**
- Given `apps.json` z wpisem `moonlight` albo `native` o `back: "key:Foo"`, when MediaStation ładuje konfigurację, then walidacja zwraca jeden błąd `$.apps[i].back` z listą dozwolonych nazw (ekran błędu), a `back: "key:Escape"` i wpis bez pola `back` przechodzą.
- Given bieżąca maszyna (UM760) bez działającego Notatnika i MediaStation, when `tools/check-native-tracer.ps1` przy Notatniku na pierwszym planie (kafelek `native`, `back` domyślne) naciska Escape (Back z klawiatury), then log ma `action {kind: back}`, `backPolicyApplied {policy: home}` i `appStateChanged` `foreground>background`, powłoka jest na pierwszym planie, a okno Notatnika istnieje i jest zminimalizowane.
- Given ten przebieg, when kontrola naciska OK na kafelku, then aplikacja wraca `background>foreground` z tym samym oknem, a kroki Home i „Zamknij” z 10.1 przechodzą jak wcześniej (jedno `appLaunch`, jedno `appWindowAttached`, jedno `processExited`, brak warn/error poza `appIconMissing`).

## Implementation Notes

Zaimplementowane w tej sesji (Dev, maszyna **UM760**: MEDIASTATION, F7BSI, EliteMini Series), zgodnie z zadaniami planu; plan się nie zmienił.

- `BackAction` (Core/Config): rekord z `Vk` (`null` = `home`), tabela `KeyNames` (Escape 0x1B, Backspace 0x08, BrowserBack 0xA6; `Ordinal`), `TryParse`/`Parse`, `KeyPrefix`, `AllowedNames`. Jeden parser dla `ConfigValidation.CheckBack` (nowy błąd „klawisz „Foo” nie jest znany (dozwolone: Backspace, BrowserBack, Escape)” po poprawnym formacie) i dla Orchestratora.
- `BackPolicy.OnPress(type, policy, waiting)` + `BackDecision.SendKey`; `Orchestrator.OnBackPress` obsługuje `SendToPage` / `ExitToHome` / `SendKey`. Wyjście Back wydzielone do `LeaveByBack` (wspólne dla `web` i polityki `home`); `ExitBackToHome` je wywołuje i dokłada `backResolved`. `OrchestratorResult.BackApplied` + `AppState.Back` (parsowane raz w konstruktorze przez `Describe`).
- `OrchestratorLoop`: wpis `backPolicyApplied` (info; `vk`/`cmdId` tylko dla `key`).
- Testy: `BackActionTests`, `OrchestratorBackPolicyTests` (macierz I/O), `BackPolicyTests`, `ConfigValidationTests` (nieznana nazwa, znane nazwy), `InputPolicyTests.Source` (Escape ze znacznikiem w `app` + moonlight/native), `OrchestratorLoopTests` (`backPolicyApplied`); dwa testy „does nothing as before” zastąpione, `Action_other_than_home_is_ignored` przeszedł z Back na Left (Back w native już coś robi).
- `tools/check-native-tracer.ps1`: kroki N2b (Escape → `action back`, `backPolicyApplied {policy: home}` bez `vk`/`cmdId`, brak `keyInjection`, foreground>background, shell na wierzchu, okno Notatnika zminimalizowane) i N2c (OK na kafelku → background>foreground, to samo okno, bez drugiego `appLaunch`/`appWindowAttached`); `IsIconic` w `Add-Type`; opis i komunikat PASS zaktualizowane. Skrypt jest przeznaczony do etapu E2E; w tym etapie (dev) nie był uruchamiany na żywo, sprawdzono tylko parsowanie w obu edycjach PowerShella.
- Bez zmian, jak w planie: `SendKey`, `KeyInjectionPump`, `InputPolicy`, `GamepadPolicy`, kontrakty Core, hosty.
- Gałąź `moonlight` + `key:Escape` pokrywają tylko testy jednostkowe (MoonlightHost to 10.3).

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 24 findings — high 0, medium 1, low 16, false 7, maybe-false 0 (low odrzucone: niski wpływ, a poprawka to nowa gałąź, parametr albo zakres)
- findings:
  - `[low]` `[patch]` Blind: nowy tekst po polsku w komentarzach i wyjątku (AGENTS.md: kod i komentarze po angielsku) — przetłumaczone: `BackPolicy`, `Orchestrator.Home.cs`, `Orchestrator.cs` (Describe), wyjątek `BackAction.Parse`.
  - `[low]` `[patch]` Blind: literał `"key:"` zduplikowany w `ConfigValidation` — `BackAction.KeyPrefix` jest publiczne i używane w walidacji.
  - `[low]` `[patch]` Blind (minor): zbędny comparer w `Dictionary` przed `ToFrozenDictionary` oraz podwójna pusta linia w `OrchestratorBackTests` — usunięte.
  - `[medium]` `[patch]` VerificationGap: żaden test nie sprawdza źródła i `TsMono` Actionu `home` przy Back z klawiatury/pada (live N2b idzie tą ścieżką) — dodany `The_home_action_of_a_back_exit_keeps_the_source_and_timestamp_of_the_press`.
  - `[low]` `[patch]` EdgeCase: testy Stopping/Background dla moonlight/native nie sprawdzały Action `back` do Shell (wiersz macierzy) — `Assert.Empty(commands)` i `Assert.Equal([back], result.Actions)`; dotyczy też uwagi IntentAlignment o słabszej asercji w Stopping.
  - `[low]` `[reject]` Blind, Edge: `Parse` w konstruktorze Orchestratora rzuca dla niezwalidowanej wartości, komunikat bez id wpisu — plan (Design Notes): wartość przechodzi walidację wcześniej, jak nieznany typ w `Describe`; naprawa to gałąź zastępcza chowająca błąd programisty.
  - `[low]` `[reject]` Blind, Edge: brak testu `waiting != null` dla moonlight/native — `waiting` to stan tylko `web` (`CloseAbandonedBack` czyści go przy opuszczeniu aplikacji), nieosiągalne.
  - `[low]` `[reject]` Blind: brak przypadków BrowserBack/Backspace na moonlight i `key:Escape` na native w testach Orchestratora — `SendKey.Vk` bierze wartość z `BackAction`, tabelę pokrywa `BackActionTests`; kolejne wiersze nie dodają ścieżki.
  - `[low]` `[reject]` Blind: Back z `home` przy oczekującym `_back` web — nieosiągalne (`_back` jest czyszczone przy każdym opuszczeniu pierwszego planu).
  - `[low]` `[reject]` Blind, IntentAlignment: test znacznika w InputPolicy potwierdza istniejące zachowanie, brak testu na szwie wykonawca-hook — plan żąda właśnie testu Escape w `app` + moonlight/native, a znacznik i `KeyInjectionPump` mają testy z 3.7.
  - `[low]` `[reject]` Blind: `backPolicyApplied` loguje `vk` dziesiętnie bez nazwy — pola zdefiniowane planem; nazwa wynika z jednej tabeli.
  - `[low]` `[reject]` Blind: N2b nie odróżnia połkniętego Back od dostarczonego (Escape w Notatniku nic widocznie nie robi) — dowodem jest `backPolicyApplied` + brak `keyInjection` + minimalizacja okna; stały `Start-Sleep 2` jak w pozostałych krokach skryptu.
  - `[low]` `[reject]` Blind: `$null -ne vk` nie odróżnia nieobecnego klucza od `null` — pętla jawnie pomija klucze bez wartości, więc klucz z `null` nie powstaje.
  - `[low]` `[reject]` Blind (minor): `AllowedNames` sortuje przy każdym wywołaniu, `switch` bez nawiasów, Theory z jednym `InlineData` — kosmetyka bez nazwanej szkody.
  - `[low]` `[reject]` Blind: brak dokumentacji nazw `key:` — `docs/` nie opisuje pola `back` (Code Map), jedynym opisem jest AD-11; lista wraca w komunikacie błędu walidacji.
  - `[low]` `[reject]` Edge: test znacznika tylko dla 0x1B, nie 0x08/0xA6 — reguła znacznika nie zależy od VK (`Marked_event_gives_no_action...` dla 0xAC we wszystkich wierszach).
  - `[low]` `[reject]` Edge: publiczny konstruktor `BackAction` przyjmuje dowolny `Vk` — poza testami jedyny producent to `TryParse`; prywatny konstruktor to dodatkowa powierzchnia bez nazwanego wołającego.
  - `[false]` `[reject]` Edge: N2c — wybór kafelka po Action `home` — w kontroli jest jeden kafelek, a N3/N4 z 10.1 działają po tym samym Home.
  - `[false]` `[reject]` VerificationGap other: `BackPolicy.IsMatch` nie istnieje w `src` — to pole `Regex BackPolicy` w `ConfigValidation.cs:212`; pusta nazwa `key:` odrzuca format (test `Back_must_be_home_or_key`).
  - `[false]` `[reject]` IntentAlignment (C): „domyślne wartości stosuje loader” bez testu z JSON — `ConfigValidationTests` (linie 87–100) ładują JSON bez pola `back` i sprawdzają `key:Escape` / `home`; diff tego nie zmienia.
  - `[false]` `[reject]` IntentAlignment (B): wykonanie `SendKey` i znacznik poza diffem — istniejące (3.7: `CommandRouter` → `IKeyInjectionPort`, `KeyInjectionPump`), plan wyklucza zmiany; żywy przebieg moonlight to odbiór epiki.
  - `[false]` `[reject]` IntentAlignment (D): znaczenie `<VK>` (tabela nazw zamiast liczb) — decyzja planu 2026-11-24 (auto), nie rozbieżność w diffie.
  - `[false]` `[reject]` IntentAlignment (E): brak dowodu przebiegu skryptu w diffie — przebieg żywy to etap E2E (`fp-e2e`), nie dev.
  - `[false]` `[reject]` IntentAlignment: skrypt silniejszy od intencji (`backPolicyApplied`) — to ślad dodany tym biletem (decyzja planu), nie błąd.

## Design Notes

Gałąź `moonlight` nie ma hosta w tym bilecie (`MoonlightHost` to wpis 3, 10.3), więc `key:Escape` → `SendKey` pokrywają tylko testy jednostkowe Orchestratora i loopa; wstrzyknięcie z `dwExtraInfo` i ignorowanie go przez hook mają już testy `KeyInjectionPump`/`InputPolicy`. Na żywo idzie dopiero w odbiorze epiki z prawdziwym Moonlightem na UM760.

`BackApplied` to ślad w `OrchestratorResult`, nie kontrakt Core: pozwala E2E odróżnić wyjście przez Back od Home z klawisza w logu (decyzja 2026-11-24 (auto)). Wartości `back` w Orchestratorze są parsowane raz w konstruktorze; config przechodzi walidację wcześniej, więc `Parse` rzuca tylko przy błędzie programisty (jak nieznany typ w `Describe`).

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń (analizatory, `BannedSymbols`).
- `dotnet test` -- expected: wszystkie testy przechodzą. Wyjątek: gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i wpisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0 (zmieniony skrypt parsuje się w obu edycjach).

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` na UM760 -- expected: exit 0 i dowody AC 2 i 3 (N2b, N2c obok N1–N4). Exit 2 to could-not-run z powodem, nie porażka. Gałęzie bez przebiegu na żywo, zapisane jawnie: `key:<VK>` (`SendKey` do Moonlighta; brak `MoonlightHost` do 10.3, pokrywają testy jednostkowe), `home` dla `moonlight` i `key` dla `native` (polityki niedomyślne, testy jednostkowe), Home z kombinacji pada (brak pada w kontroli, `GamepadPolicyTests` + test Orchestratora). Prawdziwy Plex i Moonlight są w odbiorze epiki na UM760.

## Auto Run Result

Status: built (2026-11-24, Dev, UM760: MEDIASTATION, F7BSI, EliteMini Series).

**Zmiana:** Back w trybie `app` nad `moonlight` / `native` rozstrzyga pole `back` wpisu: `home` daje sekwencję Home (wspólny `LeaveByBack`, Action `home` do Shell z fazą, źródłem i `TsMono` Back), `key:<nazwa>` daje jedną `SendKey` (bez snapshotu, routingu, Actions i zmiany stanu). Jeden parser `BackAction` w Core dla walidacji configu i Orchestratora; tabela nazw Escape/Backspace/BrowserBack; nieznana nazwa to błąd `$.apps[i].back`. Nowy wpis logu `backPolicyApplied`. Kontrola `tools/check-native-tracer.ps1` ma kroki N2b/N2c (do etapu E2E).

**Pliki:** `src/MediaStation.Core/Config/BackAction.cs` (nowy parser), `ConfigValidation.cs` (błąd nieznanej nazwy), `Orchestrator/BackPolicy.cs`, `Orchestrator.cs`, `Orchestrator.Home.cs` (decyzja, `LeaveByBack`, `BackApplied`), `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` (`backPolicyApplied`), testy (`BackActionTests`, `OrchestratorBackPolicyTests`, `BackPolicyTests`, `ConfigValidationTests`, `InputPolicyTests.Source`, `OrchestratorLoopTests`, `OrchestratorBackTests`, `OrchestratorHomeTests`), `tools/check-native-tracer.ps1`.

**Przegląd (thorough, 4 soczewki):** 24 ustalenia. Patche: 5 (1 medium: brak testu źródła/`TsMono` Actionu `home` przy Back; 4 low: język nowych komentarzy, duplikat `"key:"`, kosmetyka, asercja Action `back` do Shell w testach Stopping/Background). Odroczone: 0. Odrzucone: 19, każde z powodem w `## Review Triage Log` (7 `false`, 12 `low` bez realnej szkody albo z poprawką większą niż problem).

**Weryfikacja (UM760):** `dotnet build` — 0 błędów, 0 ostrzeżeń. `dotnet test` — 4014 zaliczonych, 0 niepowodzeń, 0 pominiętych (test DW-301 nie padł). `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` — exit 0 w `powershell` i w `pwsh`; `check-native-tracer.ps1` parsuje się w obu edycjach (0 błędów). Audyt macierzy I/O: każdy wiersz ma test, który przeszedł (native `home`, moonlight `key:Escape`, odwrócone polityki, `long`/`repeat`, Starting/Stopping/Background, OSK, Home z pada, nieznana nazwa i zły format, własny klawisz ze znacznikiem). Live (N2b/N2c) nie uruchamiano: to etap E2E.

**Decyzje (auto):** tabela nazw `key:`; `backPolicyApplied` jako ślad, nie kontrakt Core (z planu, 2026-11-24); poprawka review: komentarze i wyjątki po angielsku (AGENTS.md, 2026-11-07).

**Follow-up review:** `followup_review_recommended: false` (jeden patch medium, żaden high; nazwane ryzyko: brak).

**Ryzyka szczątkowe:** żywy Back z `key:<VK>` i `moonlight` do odbioru epiki z prawdziwym Moonlightem (MoonlightHost to 10.3); N2b/N2c nie były jeszcze uruchomione na żywo (etap E2E).

## E2E checks

Machine: **UM760** (`MEDIASTATION`, board `F7BSI`, model `EliteMini Series`). HEAD: `081185ea22385b141050d34782791e48f1d74865`. Run 2026-11-24 about 07:40 (check took 18.9 s). Evidence folder: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\native-tracer-evidence-20261124-074006`.

| Scenario | Command / action | Result | Evidence |
|---|---|---|---|
| Build of HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (exit 0) | publish folder built |
| N1 before OK | `tools/check-native-tracer.ps1`, no Notepad, no appWindowAttached | pass | log: appWindowAttached 0, Notepad processes 0 |
| N2 OK on the tile starts Notepad stand-in (own file) | check step N2 | pass | appStateChanged notRunning>starting, starting>foreground; root 7252, adopted False; `n2-foreground.png` |
| N2b Back (Escape) on native `back` default = home | check step N2b | pass | `action back` x1, `backPolicyApplied {appId: plex, policy: home}` (no vk/cmdId), `keyInjection` x0, appStateChanged foreground>background, shell foreground, Notepad window minimized; `n2b-back.png` viewed: shell with Plex tile "W tle, wyciszony" |
| N2c OK on tile returns the same window | check step N2c | pass | appStateChanged background>foreground, window foreground, no new appLaunch/appWindowAttached; `n2c-resumed.png` |
| N3 Home, N4 Zamknij (as in 10.1) | check steps N3, N4 | pass | foreground>background; stopping>notRunning, appStopped graceful, processExited 1 cause stop, window and Notepad gone |
| Whole check | exit code | pass (exit 0) | appLaunch=1 appWindowAttached=1 processExited=1; no warn/error entries in the evidence log |

Branches that did not occur live (recorded explicitly): `key:<VK>` `SendKey` to Moonlight (no MoonlightHost until 10.3; covered by unit tests `OrchestratorBackPolicyTests`, `OrchestratorLoopTests`, `InputPolicyTests.Source`); `home` for `moonlight` and `key:` for `native` (non-default policies, unit tests); Home from a gamepad combination (no pad, `GamepadPolicyTests` + Orchestrator test). Real Plex and Moonlight belong to the epic acceptance on UM760. Unit tests were not rerun (the build's, passed there).

E2E verdict: pass
