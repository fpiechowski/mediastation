---
title: 'AudioRouter: unieważnione urządzenie sesji to wpis info, nie audioSessionFailed'
type: 'bugfix'
ticket: '6'
created: '2026-11-09'
status: done
baseline_revision: '69e838fff3b080b5a0bd3dff42d78f43ddf93555'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      Menedżer sesji urządzenia, które zostaje aktywne, ale jego enumeracja sesji rzuca, zostaje w pamięci podręcznej backendu, więc nowe sesje tego urządzenia mogą nie dostać reguły audio. (DW-174)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-174 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs, `Enumerate` (catch na urządzenie) i `ManagerFor` (`_managers`)
    severity: low (unverified)
---

<intent-contract>

## Intent

**Problem:** Skan AudioRoutera (`AudioRouterEngine.Apply`) loguje każdy wyjątek sesji jako `warn audioSessionFailed`, także `COMException 0x88890004` (`AUDCLNT_E_DEVICE_INVALIDATED`), który w S42 dały sesje Edge na urządzeniach audio znikających razem z hubem USB; sześć takich ostrzeżeń oblało asercję „bez ostrzeżeń” i zasłania prawdziwe awarie.

**Approach:** Wyjątek z HRESULT `0x88890004` w obsłudze sesji daje jeden wpis `info audioSessionInvalidated {pid, reason: "deviceInvalidated"}` na sesję, a nowe zgłoszenie unieważnienia zwalnia backend COM, żeby następny skan zbudował świeże menedżery sesji i reguła objęła sesje nowego urządzenia (AD-5). Każdy inny wyjątek zostaje `warn audioSessionFailed` jak dziś.

</intent-contract>

## Implementation Notes

Oneshot: zmiana w jednym pliku produktu (`src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs`, ok. 25 linii) i testy w `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs` (fałszywa sesja rzucająca `COMException` z `0x88890004`).

### Maszyna

`powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` → `MEDIASTATION`, `F7BSI`, `EliteMini Series`: **ran on UM760**. Sesja bez uprawnień administratora. Wyjście dźwięku: `2 - DELL P2415Q (AMD High Definition Audio Device)` `{384ef234…}` wprost na HDMI.

### Przyczyna z S42 (log produktu + dziennik zdarzeń Windows)

Czas lokalny UM760 = UTC+1 (Central European Standard Time). W każdej z trzech chwil S42 dziennik Windows pokazuje to samo, a nie uśpienie ani wygaszenie ekranu (limit wygaszania AC = 0, brak Kernel-Power 42/107 w System; system restartował się o 17:35Z, przed oknem S42):

| S42 (UTC) | Kernel-PnP/Device Management (lokalnie) | Audio/Operational 65 (lokalnie) |
|---|---|---|
| 17:57:09.875Z, 17:57:09.927Z | 18:57:07.306 `USB\VID_05E3&PID_0610\7&3a944ce5&0&3` surprise removed (27 urządzeń), 18:57:09.812 `USB\VID_05E3&PID_0626…` surprise removed | 18:57:09.840–.869: `USB Audio Device` `{457f710e…}` i `JBL Quantum Stream` `{070caeea…}` (render i capture) → `NewState=4` (NOTPRESENT) |
| 18:12:10.040Z ×2 | 19:12:07.356 i 19:12:09.990 ten sam hub surprise removed | 19:12:10.015–.044 te same urządzenia → 4 (wróciły 19:11:48 → 1) |
| 21:00:41.274Z, .275Z | 22:00:38.649 i 22:00:41.219 ten sam hub surprise removed | 22:00:41.248–.280 te same urządzenia → 4 (wróciły 21:58:30 → 1) |

Wniosek: Assumption epiki potwierdzona co do mechanizmu (sesja audio Edge, której urządzenie zniknęło), ale nie co do urządzenia: to nie monitor HDMI, tylko urządzenia audio USB (`USB Audio Device`, `JBL Quantum Stream`) za hubem Genesys `VID_05E3` (`PID_0610` z 27 urządzeniami i `PID_0626` SuperSpeed), który znikał z magistrali. Skan wywołany powiadomieniem urządzenia (35 ms po zdarzeniu 65) trafił w sesje Edge (pid 15112 i 14576) na znikającym urządzeniu: `ISimpleAudioVolume.GetMute` rzucił `0x88890004`. To nie prawdziwa awaria: reguła działała dalej, np. 20:19:22Z `audioSessionMuted` dla 3 sesji (w tym nowej sesji pid 14576) i `audioRuleApplied {muted: true, sessions: 3}`. Dziś hub i oba urządzenia USB są nieobecne (`Get-PnpDevice`: `Unknown`), jedynym aktywnym wyjściem jest HDMI. Punkt 5 kryteriów (zostaje `warn`) więc nie zachodzi; obowiązują 1–4.

Historia stanu `{384ef234…}` (HDMI) w Audio/Operational: wyłączenie monitora daje `NewState=8` (UNPLUGGED), np. 2026-11-08 22:39:07 → 8, 22:39:30 → 4 → 1, więc zdarzenie unieważnienia na tej maszynie może dać tylko odłączenie wyjścia HDMI przy wyłączonym ekranie (`SC_MONITORPOWER`).

### Zmiana

- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs`: stała `DeviceInvalidatedHResult` (`0x88890004`); w `Apply` wyjątek sesji z tym HRESULT idzie do `ReportOnce(..., "audioSessionInvalidated", "deviceInvalidated", level: Info)` bez obiektu błędu, a pozostałe zostają `warn audioSessionFailed {reason: <typ>}` z `err`. `ReportOnce` dostał parametr `level` i zwraca, czy zapisał wpis; nowe zgłoszenie unieważnienia ustawia `_dropBackendAfterSweep`, a `finally` w `SweepCore` po zwolnieniu uchwytów sesji zwalnia backend (następny skan tworzy `CoreAudioSessionBackend` od nowa: świeży enumerator i menedżery sesji). Deduplikacja jak dotąd: jeden wpis na klucz sesji, dopóki sesja jest w enumeracji; ponowne zniknięcie i powrót daje nowy wpis.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs`: `FakeSession.Failure` (dowolny wyjątek z wywołań mute) i `DeviceInvalidated()` = `COMException` z HRESULT `0x88890004`; 6 nowych testów: info bez `warn` przy regule odciszenia (S42) i przy końcu reguły (`ForgetProcessTree`), reguła na sesji nowego urządzenia po unieważnieniu starej (AC 2), nowy wpis przy ponownym unieważnieniu, jedno odtworzenie backendu na nowe unieważnienie, inny `COMException` (`E_FAIL`) zostaje `warn` i nie rusza backendu (AC 3).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-174 (menedżer urządzenia aktywnego, którego enumeracja rzuca, zostaje w pamięci podręcznej backendu; poza zakresem, niezaobserwowane w S42).
- Decyzja (2026-11-09 (auto)): nazwa wpisu `audioSessionInvalidated` z `reason: "deviceInvalidated"` (nowy `msg`, nie `audioSessionFailed` na `info`), żeby asercje odbioru po `msg` nie myliły go z awarią; AD-5 bez zmian, bo reguła mówi o stanie docelowym i nowych sesjach, a nie o poziomach wpisów.

### Dowody (ran on UM760, HEAD `69e838f` + zmiana)

- Testy na kodzie bazowym (tylko nowe testy): `dotnet test tests/MediaStation.Core.Tests --filter FullyQualifiedName~AudioRouterEngineTests` → 46 testów, 5 czerwonych (wszystkie nowe poza „inny błąd zostaje warn”, który opisuje dzisiejsze zachowanie), kod 2.
- Po zmianie ten sam filtr: 46/46, kod 0. Kontrola scalenia 1, `dotnet test`: 2879/2879, kod 0. Kontrole 2–4 nie dotyczą (bez zmian w `web/`, plikach kontroli D-pada i `tools/*.ps1`).
- `tools/check-smoke.ps1 -Publish` (kontrola procesu, okna i logu na Release z tą zmianą): `VERDICT PASS`, kod 0, dowody `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261109-195258` (`watching-1.png`, `watching-2.png`); bramka profilu w przebiegu 1, pominięta w 2. Przed przebiegiem: brak osieroconego kiosku Edge profilu `netflix` i nasłuchu na 9224 (jedyny `msedge.exe` bez `--type=` to `--no-startup-window` z 13:25 lokalnie).
- Przebieg żywy: `%LOCALAPPDATA%\MediaStation\logs\probe-12.6-20261109\` (`invalidation-probe.ps1`, `tone.mjs`, `probe.jsonl`, `audio-entries.jsonl`, `warn-error.jsonl`, `endpoint-events.jsonl`, `power-events.jsonl`). Opublikowany MediaStation (pid 7892), OK na kafelku `netflix` (`/browse`, bez tytułu), prawie niesłyszalny ton WebAudio przez `Runtime.evaluate` na 9224, Home → `audioRuleApplied {rootPid: 16204, muted: true, sessions: 1}` (sesja pid 6616), potem `SC_MONITORPOWER` off. Wynik:
  - Wyłączenie ekranu na UM760 to nie odwracalne zdarzenie ekranu, tylko Modern Standby: Kernel-Power 506 „Przyczyna: SC_MONITORPOWER” o 19:54:45Z i znów 20:02:07Z, wyjście 507 „Power Button” o 20:01:38Z i 21:30:11Z. Sonda zatrzymała się w drugim cyklu (12-sekundowe przerwy trwały 7 i 88 min), a sesja agenta się skończyła; kolejnych cykli i fazy z regułą odciszenia nie było. Uśpienie o 21:30:37Z wywołał `winlogon.exe` (Kernel-Power 187, `SetSuspendState`), nie sonda; maszyna wstała 2026-11-10 07:29Z.
  - HDMI `{384ef234…}` przeszło w `UNPLUGGED` (8) o 19:54:47Z i wróciło (4 → 1) o 20:01:40Z, ale skan nie dostał `0x88890004`: w standby nie było skanu, a po wybudzeniu sesja Edge powstała na nowo i reguła ją objęła: 20:01:44.963Z `audioSessionMuted {rootPid: 16204, pid: 6616}` (AC 2 na żywo). Urządzenia USB za hubem `VID_05E3` wróciły na chwilę przy wybudzeniu (21:01:44 lokalnie → 1, 21:02:17 → 4), zgodnie z obrazem z S42.
  - Log okna 19:54:22Z–21:30:28Z: 4 wpisy `audio` (bez `audioSessionFailed` i bez `audioSessionInvalidated`), `warn` tylko 3 × `appIconMissing` (dozwolone w planie odbioru), zero `error`; `stop {exitCode: 0}` o 21:30:28Z (zamknięcie przy wybudzeniu, nie przez sondę).
  - Część żywa AC 1 i 3 nie dotyczy (decyzja Sofii): na tej maszynie jedyne dozwolone zdarzenie ekranu usypia system, czego brief zabrania powtarzać, a wyłączenie urządzenia odtwarzania (`Disable-PnpDevice`) wymaga uprawnień administratora, których sesja nie ma. Dowodem są testy z fałszywą sesją rzucającą `0x88890004`.
  - Ustawienia przed i po: limit wygaszania ekranu AC `0x00000000` przed i po (niezmieniany), urządzenie domyślne i stan urządzeń nie były zmieniane (wyjście HDMI `OK` przed i po). Po przebiegu brak procesu MediaStation i kiosku profilu `netflix`; konfiguracja kafelka nietknięta.

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter FullyQualifiedName~AudioRouterEngineTests` -- expected: nowe testy czerwone na `69e838f` (bez poprawki), zielone po niej
- `dotnet test` (merge check 1) -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` -- expected: kod 0 (proces, okno, brak `warn`/`error`)

**Manual checks (if no CLI):**
- Żywy przebieg z regułą audio na sesji Edge na HDMI i `SC_MONITORPOWER` off/on: log bez `warn audioSessionFailed`; przy `0x88890004` jeden `info audioSessionInvalidated` na sesję; po powrocie ekranu reguła obejmuje sesję nowego urządzenia. Brak `0x88890004` w przebiegu → część żywa nie dotyczy z powodem (decyzja Sofii), dowodem testy z fałszywą sesją.

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 16, false 4, maybe-false 0
- findings:
  - `[low]` `[reject]` blind-hunter: `_reported` wspólny dla wszystkich `msg`, więc sesja z wcześniejszym `audioSessionFailed`/`audioSessionSkipped` przy późniejszym unieważnieniu nie dostaje wpisu ani zwolnienia backendu — prawda, ale sesje Edge mają `ISimpleAudioVolume` (bez `audioSessionSkipped`), a awaria i unieważnienie tego samego klucza w jednym życiu sesji to rzadkość; skutek to brak wpisu `info`, nie `warn` (AC 1 trzyma). Poprawka wymaga osobnego zbioru stanu i nowej reguły ponawiania zwolnienia.
  - `[low]` `[patch]` blind-hunter: asercja `audioSessionMuted` pid 300 w teście AC 2 spełniona już przez pierwszą sesję — zmieniona na `Assert.Equal(2, ...)`.
  - `[low]` `[reject]` blind-hunter: żaden test nie pokazuje, po co odtwarzać backend (fałszywy backend nie ma stanu na instancję) — zwolnienie przypina `New_invalidation_recreates_the_backend_once...` (licznik fabryki); nieaktualny menedżer to zachowanie COM, którego fałszywka nie modeluje; obronny krok opisany w komentarzu i DW-174.
  - `[low]` `[patch]` blind-hunter: komentarz podaje zły powód zwolnienia (nowe urządzenie i tak dostaje nowy menedżer) — komentarz mówi teraz o punkcie końcowym, który zostaje aktywny po resecie.
  - `[low]` `[reject]` blind-hunter: ścieżka `IChannelAudioVolume` z unieważnionym urządzeniem bez testu, a `Failure` w `TrySetMute` nieosiągalne — ten sam `catch` w `Apply` obsługuje każdy wyjątek z `Enforce`/`Unassign`, więc brak osobnego zachowania; symetria fałszywki nieszkodliwa.
  - `[false]` `[reject]` blind-hunter: inne HRESULT utraty urządzenia (`0x88890026`, `0x88890010`) zostają `warn` — tego wymaga AC 3 („inny wyjątek … `warn audioSessionFailed` jak dziś”); ticket nazywa tylko `0x88890004`.
  - `[low]` `[reject]` blind-hunter: `audioRuleApplied.sessions` liczy unieważnioną sesję, a wpis nie ma `rootPid` — liczenie sprzed tej zmiany; `rootPid` wymaga wyniesienia `governing` poza `try`, a `pid` wystarcza do powiązania w logu.
  - `[low]` `[reject]` blind-hunter: `_dropBackendAfterSweep` jako pole zamiast wyniku `Apply` — styl, bez nazwanej szkody.
  - `[low]` `[reject]` blind-hunter: Notes epiki (Assumption) i AD-5 bez zmian; plan nieśledzony — brief zabrania zmiany epiki i innych wpisów, a architektura należy do Winstona: oba w `Open` handoffu dla Build leada; plan jest commitowany w Finalize.
  - `[low]` `[patch]` blind-hunter: DW-174 przypisuje decyzję Build leadowi — `owner` mówi teraz „wpis 10 (decyzja (auto) budowy 12.6, 2026-11-09; do potwierdzenia przez Build leada)”, a `reason` podaje, czemu poza 12.6.
  - `[low]` `[reject]` edge-case-hunter: klucz już w `_reported` → brak wpisu i zwolnienia — ten sam powód co pierwszy wiersz.
  - `[low]` `[reject]` edge-case-hunter: sesja w enumeracji, która „wyzdrowiała” po odtworzeniu backendu i znów jest unieważniona, jest cicha — unieważniony `IAudioSessionControl` nie wraca do życia, a nowa sesja przychodzi przez świeży enumerator; skutek najwyżej brak wpisu `info`, nie `warn`.
  - `[false]` `[reject]` edge-case-hunter: inne HRESULT utraty urządzenia zostają `warn` — wymaga tego AC 3.
  - `[low]` `[patch]` edge-case-hunter: pusta asercja `audioSessionMuted` pid 300 — ta sama poprawka co wyżej.
  - `[false]` `[reject]` edge-case-hunter: lepki `Disposed` nie odróżni drugiego zwolnienia — `Assert.Equal(2, created)` po dwóch kolejnych skanach wykrywa każde dodatkowe zwolnienie (byłoby 3).
  - `[low]` `[reject]` edge-case-hunter (claim): „jeden wpis `info` na sesję” może pominąć sesję z kluczem już zgłoszonym — ten sam powód co pierwszy wiersz.
  - `[low]` `[reject]` verification-gap (other finding): zwolnienie backendu pomijane przy kluczu już w `_reported` — ten sam powód co pierwszy wiersz; soczewka nie znalazła luk weryfikacji.
  - `[low]` `[reject]` intent-alignment: test AC 2 przechodzi bez zwolnienia backendu, a AC 2 na warstwie COM nie jest zmierzone — reguła na sesji nowego urządzenia wynika z dopasowania po drzewie PID (przypięte testem); przebieg żywy pokazał ją na odtworzonej sesji po wybudzeniu (20:01:44.963Z); reszta jak w trzecim wierszu.
  - `[low]` `[reject]` intent-alignment: wniosek o Assumption (USB za hubem, nie HDMI) tylko w planie — `Open` handoffu dla Build leada (brief: nie zmieniać epiki).
  - `[false]` `[reject]` intent-alignment: odczyt „jeden wpis na sesję” jako jeden na utratę urządzenia (6 wpisów `info` dla S42) — zamierzony i przypięty testem `Session_that_comes_back_invalidated_again...`; każda utrata to osobne zdarzenie z nazwanym powodem, a asercja S42 liczy poziomy, nie liczbę wpisów `info`.

## Auto Run Result

- Zmiana: wyjątek sesji z HRESULT `0x88890004` (`AUDCLNT_E_DEVICE_INVALIDATED`) daje jeden wpis `info audioSessionInvalidated {pid, reason: "deviceInvalidated"}` na sesję i utratę urządzenia, bez `warn`, a nowe zgłoszenie zwalnia backend COM, żeby następny skan zaczął od świeżego enumeratora; każdy inny wyjątek zostaje `warn audioSessionFailed`.
- Pliki: `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` (klasyfikacja HRESULT, poziom w `ReportOnce`, zwolnienie backendu po skanie); `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs` (fałszywa sesja z `COMException 0x88890004`, 6 testów); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-174); ten plan.
- Przegląd: 4 soczewki, 20 ustaleń; 3 poprawki (wszystkie `low`: asercja testu AC 2, komentarz, `owner` DW-174), 0 odłożonych, 17 odrzuconych z powodem w Review Triage Log.
- Follow-up review: `false` (poprawki tylko `low`: 0 high, 0 medium, 3 low).
- Weryfikacja: nowe testy czerwone na `69e838f` (5 z 6, szósty to dzisiejsze zachowanie), zielone po zmianie; `dotnet test` 2879/2879, kod 0 (przed i po poprawkach przeglądu); `tools/check-smoke.ps1 -Publish` kod 0 (PASS); przebieg żywy opisany w „Dowody”: AC 2 widoczne na żywo, część żywa AC 1 i 3 nie dotyczy (brak `0x88890004`).
- Ryzyka resztkowe: zwolnienie backendu nie jest sprawdzone na prawdziwym COM (resetu punktu końcowego nie da się wywołać na UM760 bez administratora); DW-174 (menedżer urządzenia aktywnego z porażką enumeracji). `SC_MONITORPOWER` na UM760 wprowadza system w Modern Standby, więc nie jest odwracalnym zdarzeniem ekranu, jak zakładał brief.