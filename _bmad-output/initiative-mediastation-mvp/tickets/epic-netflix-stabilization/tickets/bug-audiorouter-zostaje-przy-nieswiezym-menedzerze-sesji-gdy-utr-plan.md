---
title: 'AudioRouter zostaje przy nieświeżym menedżerze sesji, gdy utrata urządzenia nie trafi do logu'
type: 'bugfix'
ticket: '11'
created: '2026-11-11'
status: 'built'
baseline_revision: '786310750227f7e6e4d104be32f3db7477e42bb7'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Rzut ostatniej porażki urządzenia w skanie (`throw lastFailure!`) gubi oryginalny ślad stosu, więc `warn audioUnavailable` pokazuje stos z `Scan`, nie z wywołania COM.
    evidence: |-
      Zachowanie sprzed zmiany (ta sama instrukcja w starej pętli `CoreAudioSessionBackend.Enumerate`), przeniesione bez zmian; poprawka: `ExceptionDispatchInfo.Capture(lastFailure).Throw()`. Zgłosiły blind-hunter i edge-case-hunter w przeglądzie 12.11.
    location: >-
      src/MediaStation.App/Platform/Audio/AudioManagerCache.cs, Scan (rethrow)
    severity: low
  - summary: >-
      `CoreAudioSessionBackend.Activate` rzutuje `(IAudioSessionManager2)activated` poza try, więc przy `InvalidCastException` obiekt aktywacji nie dostaje `ReleaseComObject` (zwolni go dopiero GC), a urządzenie jest aktywowane od nowa w każdym skanie.
    evidence: |-
      Kod sprzed zmiany (12.10), nietknięty przez 12.11; rzut praktycznie nieosiągalny, bo `Activate` z IID `IAudioSessionManager2` zwraca ten interfejs. Zgłosił blind-hunter.
    location: >-
      src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs, Activate
    severity: low
  - summary: >-
      Inne HRESULT-y oznaczające utracone urządzenie albo odłączony obiekt COM (np. `RPC_E_DISCONNECTED` 0x80010108, `AUDCLNT_E_SERVICE_NOT_RUNNING`) dają `warn audioSessionFailed` raz i nie porzucają backendu.
    evidence: |-
      Niezweryfikowane: nie wiadomo, czy nieświeży menedżer sesji Core Audio rzuca coś poza `AUDCLNT_E_DEVICE_INVALIDATED`; S42 pokazało tylko 0x88890004. Rozstrzyga log `audioSessionFailed` z `reason`/HRESULT z odbioru S42 albo dokumentacja Core Audio. Ticket nazywa tylko 0x88890004. Zgłosił edge-case-hunter.
    location: >-
      src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs, Apply (klasyfikacja HRESULT)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** W `AudioRouterEngine.Apply` porzucenie backendu po `AUDCLNT_E_DEVICE_INVALIDATED` (`0x88890004`) zależy od wyniku `ReportOnce` („zapisano wpis”), a `_reported` to jeden zbiór kluczy sesji wspólny dla `audioSessionSkipped`, `audioSessionFailed` i `audioSessionInvalidated`, czyszczony tylko przy zniknięciu sesji z enumeracji. Sesja z wcześniejszym wpisem albo drugi reset urządzenia, które zostaje aktywne, nie daje ani wpisu, ani porzucenia, więc reguła audio działa dalej na nieświeżym menedżerze (retro F2.1). Pętla skanu urządzeń w `CoreAudioSessionBackend.Enumerate` (kolejność `Failed(id)` → `EndScan` → rzut) nie ma testu, bo plik z COM nie jest linkowany do testów (F2.2).

**Approach:** Decyzja o porzuceniu backendu z samego HRESULT: każdy skan, w którym jakakolwiek sesja rzuciła `0x88890004`, kończy się porzuceniem backendu. Deduplikacja logu per (klucz sesji, `msg`): `audioSessionSkipped` i `audioSessionFailed` raz na sesję, dopóki jest w enumeracji (jak dziś); `audioSessionInvalidated` raz na utratę, czyli znacznik sesji gaśnie w skanie, w którym ta sesja nie rzuciła `0x88890004`. Pętlę skanu urządzeń przenieść do metody bez COM w `AudioManagerCache<TManager>` (plik już linkowany do testów) i dać jej testy.

## Boundaries & Constraints

**Always:** Komunikaty, poziomy i pola wpisów bez zmian (`info audioSessionInvalidated {pid, reason: deviceInvalidated}` bez `err`, `warn audioSessionFailed {pid, reason: <typ>}` z `err`, `warn audioSessionSkipped {pid, reason: noVolumeInterface, rootPid}`). `AudioRouterEngine` nie rzuca. Kolejność w skanie urządzeń bez zmian: `GetCount` → `BeginScan` → na każde urządzenie (`Item` poza try; odczyt id, `Use` z aktywacją, sesje; catch `COMException`/`InvalidCastException` → `Failed(id)` gdy id znane, licznik porażek; finally zwolnienie urządzenia) → `EndScan` → rzut ostatniej porażki, gdy `count > 0` i padły wszystkie. Nowe komentarze w kodzie i nazwy testów po angielsku.

**Never:** Bez zmian w `architecture-mediastation.md` (AD-5 i AD-15 nie opisują deduplikacji ani backendu; reguła się nie zmienia). Bez żywej utraty urządzenia, bez `SC_MONITORPOWER`, bez wyłączania i przełączania urządzeń audio (decyzja Sofii 2026-11-10 (auto); żywą utratę daje S42 odbioru). Bez zmian w `AudioSweepSchedule`, `Win32AudioRouterPort` i interfejsie `IAudioSessionBackend`. Bez przepisywania istniejących polskich komentarzy.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Utrata po innym wpisie | sesja ma już `audioSessionSkipped` albo `audioSessionFailed`, potem rzuca `0x88890004` | jeden `info audioSessionInvalidated`; backend porzucony po skanie; następny skan woła fabrykę backendu | bez `warn` z utraty |
| Druga utrata tej samej sesji | rzut `0x88890004`, potem skan bez rzutu (sesja w enumeracji), potem znów rzut | dwa wpisy `audioSessionInvalidated`; backend porzucony po każdym skanie z rzutem | — |
| Utrata trwa | sesja rzuca `0x88890004` w kolejnych skanach | jeden wpis (bez zalewu); backend porzucany po każdym takim skanie, raz na skan także przy kilku sesjach | — |
| Inny błąd | wywołanie rzuca inny wyjątek | `warn audioSessionFailed` raz; backend zostaje | — |
| Skipped i Failed tej samej sesji | sesja bez interfejsów, potem rzuca inny wyjątek, kolejne skany | każdy z dwóch wpisów raz | — |
| Wszystkie urządzenia rzucają | każde urządzenie rzuca w `Use`/sesjach | wyjątek (ten sam obiekt ostatniej porażki) idzie dalej; menedżery zwolnione przed rzutem; następny skan aktywuje je od nowa | `EndScan` przed rzutem |
| Część urządzeń rzuca | jedno z dwóch rzuca | bez rzutu; tylko jego menedżer zwolniony i aktywowany od nowa w następnym skanie | — |
| Odczyt id rzuca | `readId` rzuca | liczy się jako porażka, bez `Failed`; inne urządzenia bez zmian | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- `Apply` (catch sesji, `:256-270`), `ReportOnce` (`:415-434`), `_reported` (`:35`), `_reported.IntersectWith(present)` (`:278`), `_dropBackendAfterSweep` (`:38`, ustawiany w `Apply`, zerowany w `SweepCore` `:179`, użyty w `finally` `:196`). Stała `DeviceInvalidatedHResult` zostaje.
- `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs` -- `Enumerate` (`:53-129`): pętla urządzeń `:64-103` do zastąpienia wywołaniem nowej metody cache; `ReadDeviceId`, `Activate`, `AddSessions` zostają i idą jako delegaty. Reszta (`_notified`, `DropVolumeEventsExcept`, catch zwalniający sesje) bez zmian.
- `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs` -- miejsce nowej metody skanu bez COM (`BeginScan`/`Use`/`Failed`/`EndScan` już tu są); plik linkowany w `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:48`, więc bez zmiany csproj.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs` -- fałszywki `FakeBackend`/`FakeSession` (`Failure`, `Throws`, `SimpleVolume`, `Channels`), pomocnik `DeviceInvalidated()`; wzór licznika fabryki: `New_invalidation_recreates_the_backend_once_so_session_managers_are_fresh` (`:257`) — ten test koduje „porzucenie tylko przy nowym wpisie” i trzeba go zmienić na „po każdym skanie z rzutem”.
- `tests/MediaStation.Core.Tests/AudioManagerCacheTests.cs` -- wzór `Create()`/`Manager` do testów skanu.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- w catch sesji: przy `0x88890004` zawsze `_dropBackendAfterSweep = true`, klucz do zbioru utraconych w tym skanie, wpis `info` tylko gdy klucz nie ma aktywnego znacznika utraty; po pętli znaczniki utraty zawężone do sesji utraconych w tym skanie. `_reported` kluczowany (klucz sesji, `msg`) dla Skipped/Failed, czyszczony po kluczu sesji spoza enumeracji. Doc-komentarz `ReportOnce` i komentarz w catch po angielsku, zgodne z nową regułą -- F2.1.
- [x] `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs` -- metoda generyczna po urządzeniu (np. `Scan<TDevice>(uint count, Func<uint, TDevice> item, Func<TDevice, string> readId, Func<TDevice, TManager> activate, Action<TManager> visit, Action<TDevice> releaseDevice)`) z kolejnością z Boundaries; doc-komentarz klasy uzupełniony -- F2.2.
- [x] `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs` -- `Enumerate` woła nową metodę z `devices.Item`, `ReadDeviceId`, `Activate`, `AddSessions`, `Marshal.ReleaseComObject`; zachowanie bez zmian -- jedna kopia kolejności skanu.
- [x] `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs` -- testy: utrata po `audioSessionSkipped`; utrata po `audioSessionFailed`; druga utrata sesji, która została w enumeracji (dwa wpisy, fabryka 3 razy); utrata trwająca (jeden wpis, porzucenie po każdym skanie z rzutem, raz na skan przy dwóch sesjach); Skipped i Failed tej samej sesji raz każdy; zmiana testu `:257` na nową regułę -- AC 1, 2, 5.
- [x] `tests/MediaStation.Core.Tests/AudioManagerCacheTests.cs` -- testy skanu: wszystkie rzucają (rzut tego samego wyjątku, menedżery zwolnione przed rzutem, następny skan aktywuje od nowa); jedno rzuca; `readId` rzuca; `count == 0`; każde urządzenie zwolnione -- AC 4.

**Acceptance Criteria:**
- Given sesja pod regułą, która dostała wcześniej `audioSessionSkipped`, `audioSessionFailed` albo już raz straciła urządzenie, when jej wywołanie rzuca `0x88890004`, then log ma nowy `info audioSessionInvalidated`, a następny skan tworzy backend od nowa (licznik fabryki).
- Given sesja rzucająca `0x88890004` w kolejnych skanach, when skany biegną, then jest jeden wpis i żaden `warn`, a backend jest porzucany po każdym takim skanie.
- Given sesja rzucająca inny wyjątek, when skany biegną, then jest jeden `warn audioSessionFailed`, a fabryka backendu jest wołana raz.
- Given skan backendu, w którym wszystkie urządzenia rzucają, when skan się kończy, then ten sam wyjątek wychodzi, każdy menedżer jest zwolniony przed rzutem, a kolejny skan aktywuje menedżery od nowa — w teście bez COM.
- Given nowe testy, when biegną na kodzie `7863107` (= kod audio `6b291b9`) z samymi nowymi testami, then testy reprodukcji 1–4 są czerwone (testy skanu: nie kompilują się); na poprawce `dotnet test` jest zielony; przesunięcie `EndScan` za rzut albo usunięcie `Failed(id)` w nowej metodzie daje czerwony test.

## Implementation Notes

- Silnik: `_reported` to teraz `HashSet<(string Key, string Msg)>` (Skipped i Failed mają osobne znaczniki), czyszczony `RemoveWhere` po kluczu sesji spoza enumeracji. Nowy `_invalidated` (klucze z aktywną utratą) zawężany po pętli do `lost` z tego skanu. W catch przy `0x88890004`: zawsze `_dropBackendAfterSweep = true`, wpis `info` tylko przy `_invalidated.Add`. `ReportOnce` rozdzielony na `ReportOnce` (deduplikacja Skipped/Failed) i `Report` (sam zapis; pola i poziomy bez zmian).
- Cache: `AudioManagerCache<TManager>.Scan<TDevice>(count, item, readId, activate, visit, releaseDevice)` z kolejnością z Boundaries; łapie tylko `COMException`/`InvalidCastException` (inne wyjątki lecą od razu, jak dotąd, bez `EndScan`). `CoreAudioSessionBackend.Enumerate` woła ją z `devices.Item`, `ReadDeviceId`, `Activate`, `AddSessions`, `Marshal.ReleaseComObject`; `GetCount` zostaje w backendzie przed `Scan` (który sam woła `BeginScan`).
- Testy: test `:257` przemianowany na `Every_sweep_with_an_invalidation_recreates_the_backend_so_session_managers_are_fresh` (porzucenie po każdym skanie z rzutem, backend zostaje po skanie bez rzutu). `FakeBackend` liczy `DisposeCount` (`Disposed` z niego wyprowadzony). Pomocnik `CreateCounting()` z licznikiem fabryki. W cache: fałszywe `Device` z `IdFailure`/`ActivateFailure`/`VisitFailure` i licznikiem zwolnień; dodatkowy test `Scan_lets_any_other_exception_through_at_once` utrwala dotychczasowe zachowanie dla innych wyjątków.
- `RecordingLog` nie zapisuje wyjątku, więc testy sprawdzają `reason` zamiast `err`.
- Po przeglądzie (2026-11-11): polski komentarz w catch `Apply` zastąpiony angielskim zgodnym z nową regułą (wpis per sesja i komunikat; przy utracie wpis per utratę). Dodane testy przycinania `_reported`: `Session_that_comes_back_failing_again_gets_a_new_failed_entry` i `Session_that_comes_back_skipped_again_gets_a_new_skipped_entry`; `AudioRouterEngineTests` 53/53 zielone, a usunięcie `_reported.RemoveWhere(...)` czerwieni oba (mutacja cofnięta).

## Plan Change Log

## Review Triage Log

### 2026-11-11 — Review pass
- verdicts: 23 findings — high 0, medium 1, low 13, false 7, maybe-false 2
- findings:
  - `[low]` `[defer]` blind-hunter: `throw lastFailure!` w `Scan` gubi ślad stosu — zachowanie sprzed zmiany (ta sama instrukcja w starej pętli), przeniesione bez zmian; do `deferred`.
  - `[low]` `[patch]` blind-hunter: polski komentarz w catch `Apply` („jeden wpis na sesję”) przeczy nowej regule — komentarz przepisany po angielsku: jeden wpis na sesję i komunikat, przy utracie jeden na utratę.
  - `[low]` `[reject]` blind-hunter: brak granicy odtwarzania backendu przy trwałej utracie — intencja (retro N1: porzucenie „z samego HRESULT, raz na sweep”; ticket: „każda utrata … porzucenie backendu”) wybiera porzucenie co skan; koszt zapisany w Design Notes; trwały rzut ze świeżego backendu niewykazany (urządzenie po unieważnieniu wychodzi z `ACTIVE`); nawet gdyby zaszedł, to koszt CPU bez skutku dla użytkownika, a ograniczenie dokłada stan i gałęzie.
  - `[maybe-false]` `[reject]` blind-hunter: migający endpoint daje wpis `info` co ok. 2 s — każda przerwa to utrata, zgodnie z „wpis przy każdej utracie”; czy taki endpoint istnieje, rozstrzygnąłby log S42; gdyby tak, to tylko `low` (wpisy `info`, nie `warn`).
  - `[low]` `[reject]` blind-hunter: znacznik utraty przeżywa skan bez `Apply` (`audioUnavailable`, `audioSweepFailed`) — prawda, ale skutkiem jest co najwyżej jeden brakujący wpis `info` w złożonym, rzadkim przypadku, a backend i tak jest porzucany (`DropBackend` w catch `Enumerate`); poprawka dokłada gałąź o niepewnej semantyce (sesja nieobserwowana).
  - `[low]` `[patch]` blind-hunter: brak testu powrotu sesji do enumeracji — część o `audioSessionInvalidated` fałszywa (pokrywa ją `Session_that_comes_back_invalidated_again_gets_a_new_info_entry`); część o czyszczeniu `_reported` dla Skipped/Failed prawdziwa, wspólna przyczyna z luką verification-gap — dodany test powrotu sesji z `audioSessionFailed` i `audioSessionSkipped`.
  - `[false]` `[reject]` blind-hunter: rzut z `item` zostawia menedżer w cache do ponownego użycia — każdy wyjątek z `Enumerate` trafia do catch w `SweepCore`, który woła `DropBackend` → `Dispose` → `_managers.Clear()`, więc żaden menedżer nie przeżywa.
  - `[low]` `[defer]` blind-hunter: `Activate` rzutuje poza try i przy `InvalidCastException` nie zwalnia obiektu — kod sprzed zmiany, nietknięty; do `deferred`.
  - `[false]` `[reject]` blind-hunter: `_reported` bez jawnego komparatora — domyślna równość `string` jest porządkowa, zachowanie identyczne; brak nazwanej szkody.
  - `[false]` `[reject]` blind-hunter: komentarze bez odnośnika do ticketu — komentarz w `Apply` mówi wprost „Every sweep with a loss drops the backend, whatever the log says”, decyzja jest w planie i tickecie; czytelnik nie zostaje bez wiedzy, że to świadome.
  - `[low]` `[reject]` edge-case-hunter: nieograniczone odtwarzanie backendu przy trwałej utracie — ten sam przypadek co trzeci wiersz blind-hunter; odrzucone z tego samego powodu.
  - `[low]` `[reject]` edge-case-hunter: sesja niewołana w skanie kończy znacznik i ta sama utrata daje drugi wpis — prawda dla sesji, która wypada spod reguły i wraca pod nią w trakcie utraty; skutkiem jest jeden dodatkowy wpis `info`, a poprawka dokłada zbiór „dotkniętych” sesji.
  - `[low]` `[defer]` edge-case-hunter: rzut bez `ExceptionDispatchInfo` — ten sam przypadek co pierwszy wiersz; do `deferred` (jedna pozycja).
  - `[maybe-false]` `[defer]` edge-case-hunter: inne HRESULT-y utraty (np. `RPC_E_DISCONNECTED`) nie porzucają backendu — kod sprzed zmiany; czy nieświeży menedżer rzuca coś poza 0x88890004, rozstrzyga log S42 albo dokumentacja Core Audio; gdyby tak, to `medium`, bo zostaje nieświeży menedżer z F2.1; do `deferred` jako niezweryfikowane.
  - `[low]` `[reject]` edge-case-hunter: usunięte „raz, dopóki sesja w enumeracji” pozwala na wpis co drugi skan przy migającej sesji — ten sam przypadek co czwarty wiersz blind-hunter; wymóg „wpis przy każdej utracie” wyklucza starą semantykę.
  - `[low]` `[reject]` edge-case-hunter: znacznik nie gaśnie, gdy `Apply` rzuca przed pętlą albo `Enumerate` pada — ten sam przypadek co piąty wiersz blind-hunter.
  - `[medium]` `[patch]` verification-gap: przepisane czyszczenie `_reported` (`RemoveWhere` po kluczu sesji) bez testu; odwrócenie predykatu albo usunięcie linii zostawia `dotnet test` zielonym — wspólna przyczyna z szóstym wierszem blind-hunter; dodany test powrotu sesji (Failed i Skipped, po dwa wpisy).
  - `[false]` `[reject]` intent-alignment: porzucenie co skan (B2) zamiast raz na utratę (B1) — źródło ticketu (retro N1) mówi „z samego HRESULT … raz na sweep”, a ticket „każda utrata … porzucenie backendu”; diff realizuje wskazane odczytanie.
  - `[false]` `[reject]` intent-alignment: Skipped i Failed tej samej sesji oba raz (C1) zamiast „jak dziś” dosłownie (C2) — przyczyna w tickecie to właśnie wspólny zbiór („pierwszy wpis dowolnego rodzaju blokuje wszystkie następne”), a N1 każe deduplikować per (klucz sesji, `msg`); „raz, jak dziś” dotyczy liczby wpisów danego rodzaju.
  - `[low]` `[reject]` intent-alignment: dwa resety w kolejnych skanach dają jeden wpis — bez skanu bez rzutu nie da się ich odróżnić od trwającej utraty; backend i tak jest porzucany po każdym takim skanie, więc nieświeży menedżer nie zostaje.
  - `[false]` `[reject]` intent-alignment: „następny skan aktywuje menedżery od nowa” sprawdzone tylko licznikiem fabryki — nowy `CoreAudioSessionBackend` tworzy w konstruktorze nowy `AudioManagerCache`, a stary `Dispose` woła `_managers.Clear()`; świeże menedżery wynikają strukturalnie, nie ma ścieżki, w której nowy backend dostaje stare.
  - `[low]` `[reject]` intent-alignment: okablowanie `Scan` w backendzie bez testu — AC4 żąda testu bez COM, a plik z COM nie jest linkowany; z zielonym `dotnet test` przeszłoby tylko ponowne wklejenie pętli do backendu, co jest mało prawdopodobne; żywa kontrola tracer przeszła przez prawdziwe `Scan`.
  - `[false]` `[reject]` intent-alignment: testy skanu „czerwone na `6b291b9`” tylko przez brak kompilacji — plan to przewidział, a mutacje (`EndScan` za rzutem: 2 czerwone, bez `Failed(id)`: 3 czerwone) są w Evidence; luka, którą wskazała reprodukcja 5, jest zamknięta.

## Design Notes

Utrata trwająca porzuca backend co skan (okres 1 s przy regule): koszt to nowy enumerator i menedżery na sekundę tylko dopóki sesja rzuca, a w praktyce urządzenie po unieważnieniu przestaje być `ACTIVE`, więc świeży backend tej sesji już nie wylicza. Alternatywa „porzucenie tylko przy nowym wpisie” to właśnie błąd F2.1. Znacznik utraty gaśnie w skanie bez rzutu tej sesji (także gdy nie była w nim wołana), więc kolejny rzut to nowa utrata z nowym wpisem.

Szkic w `Apply`:

```csharp
var lost = new HashSet<string>(StringComparer.Ordinal);
// catch: if (ex.HResult == DeviceInvalidatedHResult) { _dropBackendAfterSweep = true; lost.Add(key); if (_invalidated.Add(key)) log info; }
_invalidated.IntersectWith(lost);
_reported.RemoveWhere(entry => !present.Contains(entry.Key));
```

## Verification

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone 2026-11-11).

**Commands:**
- `dotnet test` (z katalogu repo) -- expected: zielone, liczba testów większa niż przed zmianą.
- Nowe testy na kodzie produkcyjnym `7863107` (tymczasowa kopia `src/` z bazy, testy z poprawki) -- expected: testy silnika z reprodukcji czerwone, testy skanu nie kompilują się; zapisać wynik.
- Mutacje w nowej metodzie skanu (`EndScan` za rzut; bez `Failed(id)`) -- expected: czerwony test każdej; cofnięte.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1` -- expected: kod 0, w logu przebiegu `audioRuleApplied` (Home wycisza, powrót odcisza przez prawdziwy `CoreAudioSessionBackend`) i brak `warn`/`error` poza dozwolonymi; bez konta Netflix (profil kontroli).

**Manual checks (if no CLI):**
- Żywa utrata urządzenia: nie dotyczy (decyzja Sofii 2026-11-10 (auto); S42 odbioru).

**Evidence (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-11):**
- `dotnet test` (z katalogu worktree): exit 0, 3014/3014 (Core.Tests 2997, App.Tests bez zmian). Core.Tests na bazie `7863107` z jej testami: 2986 metod (+11: 5 nowych testów silnika, 6 testów skanu; test `:257` zmieniony). `dotnet build MediaStation.slnx`: 0 ostrzeżeń, 0 błędów.
- Reprodukcja na kodzie `7863107` (eksport `git archive` do `%TEMP%`, testy z poprawki): `AudioRouterEngineTests` 51, czerwone 6 — wszystkie nowe i zmieniony: `Invalidation_after_a_skipped_entry_…`, `Invalidation_after_a_failed_entry_…`, `Second_loss_of_a_session_that_stayed_enumerated_…`, `Ongoing_loss_logs_once_per_session_…`, `Skipped_and_failed_entries_of_one_session_…`, `Every_sweep_with_an_invalidation_…`; pozostałe 45 zielone. `AudioManagerCacheTests` z poprawki: nie kompiluje się (`CS1061: AudioManagerCache<Manager> nie zawiera definicji „Scan”`). Kopia usunięta.
- Mutacje w `Scan` (cofnięte, `git diff` potwierdza): `EndScan` za rzutem → czerwone 2 (`Scan_where_every_device_throws_…`, `Scan_counts_a_device_whose_id_throws_…`); bez `Failed(id)` → czerwone 3 (`Scan_where_one_device_throws_…`, `Scan_releases_every_device_…`, `Scan_where_every_device_throws_…`).
- `web/`: `npm ci` exit 0, `npm run contracts` exit 0 (do publish). `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0.
- `tools/check-browserhost-tracer.ps1`: exit 0, PASS; dowody `%LOCALAPPDATA%\MediaStation\logs\browserhost-tracer-evidence-20261111-033043`. W logu przebiegu (MediaStation pid 16736, Edge rootPid 16488) 8 × `info audioRuleApplied` naprzemiennie `muted:false`/`true` (start, Home wycisza, powrót odcisza, 3 cykle), `sessions: 0` (strona `about:blank` bez dźwięku), czyli skan urządzeń przez nowe `Scan` z prawdziwym COM bez `audioUnavailable`. Jedyny `warn` przebiegu: `appIconMissing` (dozwolony). Profil kontroli, bez konta Netflix. Przed i po przebiegu bez MediaStation i bez Edge z portem debugowania.
- Po przeglądzie (2026-11-11): `dotnet test` exit 0, 3016/3016 (+2 testy przycinania `_reported`). Żywa kontrola nie powtórzona: poprawki z przeglądu to komentarz i testy, kod produkcyjny bez zmian od przebiegu tracer.

## Auto Run Result

**Status:** built (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-11).

**Zmiana:** porzucenie backendu AudioRoutera wynika z samego HRESULT `0x88890004` (każdy skan, w którym jakakolwiek sesja go rzuciła, raz na skan), niezależnie od logu. Deduplikacja logu per (klucz sesji, `msg`): `audioSessionSkipped` i `audioSessionFailed` raz na sesję w enumeracji, `info audioSessionInvalidated` raz na utratę (znacznik gaśnie w skanie bez rzutu tej sesji). Pętla skanu urządzeń `CoreAudioSessionBackend.Enumerate` przeniesiona do `AudioManagerCache.Scan<TDevice>` bez COM (plik już linkowany do testów) i przetestowana. Architektura bez zmian: AD-5 i AD-15 nie opisują deduplikacji ani cyklu życia backendu, więc bez `Update` dla Winstona.

**Pliki:**
- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` — decyzja o porzuceniu z HRESULT, `_reported` per (sesja, `msg`), `_invalidated` per utratę, `ReportOnce`/`Report`.
- `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs` — `Scan<TDevice>` z kolejnością `BeginScan` → urządzenia (`Failed(id)`) → `EndScan` → rzut.
- `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs` — `Enumerate` woła `Scan` z delegatami COM.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs` — 7 nowych testów, test `:257` zmieniony na porzucenie po każdym skanie z rzutem, `FakeBackend.DisposeCount`.
- `tests/MediaStation.Core.Tests/AudioManagerCacheTests.cs` — 6 testów `Scan`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-193, DW-194, DW-195.

**Przegląd (thorough, 4 soczewki):** 23 ustalenia — high 0, medium 1, low 13, false 7, maybe-false 2.
- Poprawki (2 wpisy): komentarz w catch `Apply` po angielsku zgodny z regułą (low); testy powrotu sesji z `audioSessionFailed` i `audioSessionSkipped` dla przyciętego `_reported` (medium, wspólna przyczyna verification-gap i blind-hunter).
- Odłożone (3 wpisy, frontmatter `deferred` i rejestr): ślad stosu w rzucie `Scan` (low, DW-193); `Activate` bez zwolnienia przy `InvalidCastException` (low, DW-194); inne HRESULT-y nieświeżego obiektu (medium unverified, DW-195).
- Odrzucone: porzucenie co skan przy trwałej utracie (wybór intencji N1, Design Notes); migający endpoint i wpis przy każdej utracie (wymóg AC2); znacznik przeżywa skan bez `Apply` lub sesję niewołaną (jeden wpis `info` w rzadkim przypadku, backend i tak porzucony); rzut z `item` (fałsz: `DropBackend` czyści menedżery); komparator `_reported` i odnośniki w komentarzach (brak szkody); rozbieżności intent-alignment B2, C1, świeże menedżery, „czerwone na 6b291b9” przez brak kompilacji (fałsz albo zgodne ze źródłem ticketu); dwa resety w kolejnych skanach i okablowanie `Scan` bez testu COM (low, nieodróżnialne lub wymagałoby testu z COM). Szczegóły w Review Triage Log.

**followup_review_recommended:** false — pierwszy przebieg, poprawki: 1 medium (test) i 1 low (komentarz), żadnej high.

**Weryfikacja:** `dotnet test` 3016/3016 exit 0; reprodukcja na `7863107` (kod audio = `6b291b9`): 6 testów silnika czerwonych, testy skanu się nie kompilują; mutacje w `Scan` (`EndScan` za rzutem: 2 czerwone; bez `Failed(id)`: 3 czerwone; bez `_reported.RemoveWhere`: 2 czerwone); `tools/check-browserhost-tracer.ps1` exit 0 PASS (`browserhost-tracer-evidence-20261111-033043`, 8 × `audioRuleApplied` przez prawdziwe `Scan`, jedyny `warn` dozwolony `appIconMissing`). Kontrole scalenia: tylko pozycja 1 (`dotnet test`); `web/` i `tools/` bez zmian. Żywa utrata urządzenia: nie dotyczy (decyzja Sofii 2026-11-10 (auto); S42 odbioru).

**Ryzyka:** przy trwałej utracie backend jest odtwarzany co skan (1 s przy regule); tracer miał `sessions: 0`, więc wyciszanie prawdziwej sesji audio nie jest pokazane w tej budowie (S42 odbioru); okablowanie `Scan` w `CoreAudioSessionBackend` bez testu jednostkowego (plik z COM niezlinkowany), sprawdzone tylko żywym przebiegiem.
