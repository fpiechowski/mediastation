---
title: 'Ekran gaśnie z szumem po starcie Netflixa i wybudzeniu: monitoring, serie z użytkownikiem, przyczyna'
type: 'bugfix'
ticket: '33'
created: '2026-11-07'
status: 'built'
baseline_revision: 'd66f37e8bae637bc9780564b4349f7286c0fe41c'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Na UM760 po starcie Netflixa z kafelka (najczęściej pierwszym po zimnym starcie systemu) albo po wybudzeniu ekran DELL P2415Q (DP, 3840x2160@60) gaśnie, pokazuje szum i wraca sam albo dopiero po odłączeniu monitora. Log MediaStation i dzienniki Windows nic nie pokazują, więc przyczyna jest nieznana, a odbiór epic-netflix-dpad na tym stoi.

**Approach:** Skrypt diagnostyczny w `tools/` zbiera w tle, poza worktree, dla każdej próby: próbki trybu wyświetlania co 1 s, znaczniki użytkownika, log MediaStation, zdarzenia Windows, log GPU Edge w wariantach B–D i ślad WPR (Decisions). Sesja `hitl` z użytkownikiem przy ekranie prowadzi najpierw serię A (pełny MediaStation: zimne starty po restarcie, potem ciepłe i wybudzenia), a potem rozbiór MediaStation na zimnych startach: B (ta sama linia poleceń Edge ze skryptu), C (B z shellem MediaStation i aktywacją okna jak w produkcie), D (B z podpięciem CDP i skryptem strony). Wariant, w którym objaw się pojawia, wskazuje sprawcę. Wynik to wskazana ścieżka z poprawką i testem albo `Source conflict:` z obejściem (kryteria 1–4 ticketu).

## Boundaries & Constraints

**Always:** Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone 2026-11-07). Pliki śladu w `%LOCALAPPDATA%\MediaStation\bug23\`, w planie ścieżki i fragmenty ±10 s. Dodatkowe flagi Edge (`--enable-logging --v=1` i inne) tylko przez parametr skryptu w wariantach B–D. Przed każdym restartem stan serii zapisany w tym planie i scommitowany po ścieżce w gałęzi worktree; użytkownik po restarcie otwiera tę sesję i pisze „wznów”. Każda seria zapowiedziana z góry jedną instrukcją, start na „start” użytkownika, potem czekanie na jego raport. Wszystko zarejestrowane w systemie (zadania Harmonogramu, sesja WPR) usunięte po serii. Netflix: tylko start, wybór profilu i odtwarzanie potrzebne do próby.

**Never:** Zmiana `BrowserLaunch` ani innego kodu produktu przed rozstrzygnięciem przyczyny. Usunięcie `hitl: true`. Zapis do pliku ticketu (dowód i obejście z kryterium 4 idą do planu i handoffu, Notes dopisuje Sofia). Zmiany w 7.34–7.36, merge, push, tag. Przełączanie okien przez użytkownika ani dopytywanie go w trakcie serii.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Próba ciepła | MediaStation działa, Netflix nie; `-Trial -Kind warm -Number n` | `trials.jsonl` ma start i stop próby; podsumowanie próby z wpisami logu MediaStation (`appLaunch`, `appWindowAttached`, `pageScreen`, `ActivateWindow`, `systemResumed`, `powerSignal`), zmianami trybu i znacznikami w jej oknie | Monitoring nie działa: kod 2 z powodem, próba się nie zaczyna |
| Zimny start | Próba `cold` uzbrojona, restart, logowanie | Monitoring startuje sam po zalogowaniu, a MediaStation dopiero po jego `ready` (≤ 60 s) | Brak `ready`: MediaStation nie startuje, wpis o tym w `trials.jsonl` |
| Znacznik | Klawisz znacznika wciśnięty przy dowolnym oknie na pierwszym planie | Wpis w `markers.jsonl` z czasem UTC i klawiszem; pierwszy plan się nie zmienia | — |
| Wariant B | MediaStation zamknięte; `-Kind b` | msedge z `profiles\netflix` i argumentami `BuildArguments` (port 9224, `--kiosk`) z `startUrl` drivera (`https://www.netflix.com/browse`) w miejscu `InitialUrl` plus `--log-file` w `bug23` i opcjonalnie `-ExtraEdgeArgs`; bez CDP i bez zmian okien; po próbie info GPU przez CDP | Profil zajęty albo MediaStation działa: kod 2, bez startu |
| Wariant C | MediaStation działa z shellem na pierwszym planie, Netflix nie; `-Kind c` | Jak B (MediaStation nie adoptuje, bo sonda działa tylko przy jego starcie), potem ta sama sekwencja aktywacji co `WindowCommandExecutor.Activate`: restore, foreground, podniesienie okna kiosku nad pasek zadań; bez CDP | Okno Edge nie pojawi się w 20 s: kod 2, Edge zamknięty |
| Wariant D | MediaStation zamknięte; `-Kind d` | Jak B, potem podpięcie CDP z metodami hosta (AD-1) i `Page.addScriptToEvaluateOnNewDocument` z `runtime.js` jak `BuildInitScript`, przeładowanie strony; bez zmian okien | CDP niedostępne w 20 s: kod 2, Edge zamknięty |
| Raport | `-Report -Number n` | Fragmenty ±10 s wokół każdego znacznika ze wszystkich źródeł | Brak plików próby: kod 1 |
| Sprzątanie | `-Uninstall` | Brak zadań `MediaStation-Bug23*`, `wpr -status` bez sesji | — |

## Decisions (user, 2026-11-07)

- WPR: jedno okno UAC przy `-Install` (i jedno przy `-Uninstall`); zadanie `MediaStation-Bug23Agent` przy logowaniu z najwyższymi uprawnieniami prowadzi WPR (profil `GPU`, tryb pliku) i próbki, sterowane plikami z `bug23\cmd\`; zimne starty mają ślad od zalogowania.
- Edge startup boost zostaje włączony przez całą serię, jak 2026-11-07; każda próba zapisuje jego stan.
- Znacznik: Scroll Lock = „zanik teraz”, Pause = „obraz wrócił”; opis słowami w tej rozmowie po próbie.
- Wybudzenie: użytkownik usypia UM760 (przycisk zasilania albo Start → Uśpij) i budzi pilotem lub klawiaturą po kilkunastu sekundach; skrypt nie usypia systemu.
- Plan zostaje w całości mimo ok. 3270 tokenów (jeden cel).
- Rozbiór A–D zamiast serii zwykłego Edge (z `--kiosk` i bez): użytkownik widział zanik tylko przy Netflixie uruchomionym przez MediaStation, a zwykły Edge różni się od niego naraz linią poleceń, CDP, skryptem strony i aktywacją okna. Kryterium 1 ticketu w tej sesji: ≥ 15 prób A (zimne ≥ 5, ciepłe ≥ 10, wybudzenia ≥ 5) i ≥ 15 prób B–D (≥ 5 zimnych na wariant) zamiast ≥ 15 startów Edge bez MediaStation. Kolejność: A, B, potem C i D; objaw już w B wskazuje przyczynę poza logiką MediaStation, a C i D idą wtedy tylko po potwierdzenie. Liczby można zmienić według częstości z A (Assumption ticketu). Dla Sofii: zmianę kryterium 1 zapisać w Notes ticketu.
- Warianty B–D startują Edge od razu na `startUrl` drivera zamiast `about:blank` (`InitialUrl`), bo bez CDP nic nie opuszcza pustej strony, a okno `--kiosk` nie ma paska adresu; pozostałe argumenty są jak w `BuildArguments`. Jedyna różnica linii poleceń wobec A to sposób otwarcia strony (A: nawigacja CDP, B: linia poleceń).
- Po próbie 1 (A zimny, objaw przy pierwszym podejściu, 0,3 s po `pageScreen browse`, bez zmiany trybu w Windows) kolejność się zmienia: następny jest B zimny, przed resztą serii A; liczby z kryterium 1 obowiązują dalej łącznie.
- Po próbach 1 i 2 (objaw 2/2, w A i w B, przy pierwszym włączeniu HDCP) seria się skraca zamiast ≥ 15 + ≥ 15: 2 ciepłe starty A i 2 wybudzenia A bez restartu (kiedy HDCP uwierzytelnia się od nowa), potem obejście po stronie monitora albo kabla i jeden zimny start A z obejściem. Wynik idzie ścieżką kryterium 4 (`Source conflict:` z dowodem i obejściem); C i D odpadają, bo objaw wystąpił już w B. Dla Sofii: zmianę liczb kryterium 1 zapisać w Notes ticketu.
- Po próbie 4: drugi ciepły start i drugie wybudzenie pomijamy (wynik 1 + 1 zgodny ze śladem HDCP). Obejście do sprawdzenia: monitor bezpośrednio na HDMI UM760 zamiast HDMI z huba USB-C; próby 5 (zimny start A) i 6 (wybudzenie A) na tym połączeniu.

</frozen-after-approval>

## Code Map

- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:177` -- `BuildArguments`: profil, `--remote-debugging-port`, `--no-first-run`, `--no-default-browser-check`, `--autoplay-policy=no-user-gesture-required`, `--kiosk`, `InitialUrl`; brak furtki na dodatkowe flagi. Tylko do odczytu; skrypt kopiuje tę listę.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:100` -- `appLaunch` (`appId`, `commandLine`, `cdpPort`, `pid`), potem `appWindowAttached`; `BrowserHost.PageMessages.cs:103` -- `pageScreen`; `Platform/System/PowerSignalReporter.cs:55` -- `systemResumed`, `powerSignal`.
- `%LOCALAPPDATA%\MediaStation\logs\mediastation-<data>.jsonl` -- log JSONL (`ts`, `level`, `src`, `msg`, `data`). `config\apps.json` -- kafelek `netflix`, `browser: edge`, `cdpPort` 9224; profil `profiles\netflix`.
- `tools/MediaStation.Checks.psm1` -- reużyć `Get-RunEntries`, `Add-Jsonl`, `Stop-Profile`, `Wait-ForegroundLock`. Wzór `-SelfTest`: `tools/check-netflix-preflight.ps1`.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:150` -- `Activate`: restore przy zminimalizowanym oknie, `TakeForeground`, potem dla kiosku Chromium `RaiseAsync` nad pasek zadań (`Win32WindowApi.cs`); wariant C odtwarza tę sekwencję w skrypcie. `BrowserLaunch.cs:208` -- `BuildInitScript` (bundle `runtime.js` owinięty configiem) dla wariantu D; `tools/netflix-dump-screens.mjs` -- wzór klienta CDP przez WebSocket w Node.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs:87` -- sonda adopcji przy starcie MediaStation dopasowuje korzeń msedge po `--user-data-dir`; Edge uruchomiony po starcie MediaStation nie jest adoptowany.
- `tools/check-smoke.ps1:72` -- `EXE` publishu Release (`src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`), start przez `Process.Start`.
- Stan UM760 2026-11-07: sesja agenta bez uprawnień administratora (WPR ich wymaga); S0 Modern Standby, Hibernate i Fast Startup dostępne; Edge startup boost aktywny (`msedge --no-startup-window --win-session-start` w Run, 17 procesów msedge); MediaStation bez autostartu; dostawcy ETW `Microsoft-Windows-DxgKrnl`, `-Display`, `-DDisplay` zarejestrowani; 133 GB wolne. `tools/inject-power.ps1` wstrzykuje sygnał do MediaStation, nie usypia systemu.

## Tasks & Acceptance

**Execution:**
- [x] `tools/bug23-monitor.ps1` -- skrypt z trybami `-Install`, `-Agent` (w tle: próbki trybu co 1 s z `QueryDisplayConfig`/`DisplayConfigGetDeviceInfo` (rozdzielczość, odświeżanie, bpc, HDR, technologia wyjścia) i `WmiMonitorBasicDisplayParams` do `samples-<data>.jsonl`, klawisze znacznika przez `GetAsyncKeyState` do `markers.jsonl`, WPR według Decisions, `ready`), `-Trial -Kind a-cold|a-warm|a-wake|b|c|d -Number n [-Seconds 90] [-ExtraEdgeArgs]`, `-ArmCold -Kind a|b|c|d -Number n` (po zalogowaniu najpierw monitoring, potem MediaStation dla A i C albo sam Edge dla B i D), `-Report -Number n`, `-Uninstall`, `-SelfTest` -- jedno narzędzie dla całej serii, bez przełączania okien.
- [x] `tools/bug23-monitor.ps1` (`-SelfTest`) -- testy offline: okno ±10 s, parsowanie znaczników i próbek, wykrywanie zmian trybu, argumenty Edge równe `BuildArguments`, skrypt strony równy `BuildInitScript` -- logika dowodu musi być sprawdzona.
- [x] `<ten plan>` (Implementation Notes, „Tabela prób”) -- serie z użytkownikiem według Decisions: A (zimne ≥ 5, ciepłe ≥ 10, wybudzenia ≥ 5), potem B, C, D (≥ 5 zimnych każdy); zmiana liczb według częstości z wpisem w Plan Change Log.
- [x] `<ten plan>` (Implementation Notes, „Wynik”) -- werdykt kryterium 1; przy przyczynie w MediaStation zadanie poprawki z plikiem produktu i testem .NET (oblewa na `baseline_revision`) w Plan Change Log, potem ≥ 15 startów i wybudzeń bez objawu; poza MediaStation `Source conflict:` z dowodem i obejściem.

**Acceptance Criteria:**
- Given monitoring działa, when użytkownik wciśnie klawisz znacznika przy Netflixie na pierwszym planie, then `markers.jsonl` ma wpis z czasem, a Netflix zostaje na pierwszym planie.
- Given seria zakończona, when czyta się tabelę prób, then każda z ≥ 15 prób A i ≥ 15 prób B–D ma rodzaj, wariant, czas, obserwację użytkownika i ścieżki śladu, a każdy zanik fragment ±10 s.
- Given dowód z serii, when ticket się kończy, then plan wskazuje ścieżkę z poprawką i testem (kryteria 2–3) albo zawiera `Source conflict:` z dowodem i obejściem (kryterium 4).
- Given seria zakończona, when `-Uninstall`, then `Get-ScheduledTask MediaStation-Bug23*` jest puste, a `wpr -status` nie pokazuje sesji.

## Implementation Notes

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; komenda z AGENTS.md, 2026-11-07 12:01 czasu lokalnego).

### Narzędzie (zadania 1–2, 2026-11-07)

`tools/bug23-monitor.ps1` (Windows PowerShell 5.1, tylko ASCII) ma tryby `-Install`, `-Agent`, `-Trial -Kind a-warm|a-wake|b|c|d`, `-ArmCold -Kind a|b|c|d` (wewnętrznie `-ColdRun` zadania `MediaStation-Bug23Cold`), `-Report`, `-Uninstall`, `-SelfTest`; opis wariantów i plików w nagłówku skryptu. Wszystko w `%LOCALAPPDATA%\MediaStation\bug23\`. Każda próba zapisuje w `trials.jsonl` rekord `start` (rodzaj, wariant, typ startu, typ rozruchu z Kernel-Boot 27, Fast Startup, stan startup boost, linia poleceń Edge, wynik startu WPR), rekordy `step` (start MediaStation, shell na pierwszym planie, start Edge, okno Edge, aktywacja c, każde wywołanie CDP d, pierwszy plan po 2 s, podsumowanie sesji CDP) i `stop` (pliki, problemy, przy kodzie 2 `failed`). Podsumowanie próby (`trial-<n>-summary.txt`) i `-Report` (`report-<n>.txt`) pokazują kroki, zmiany trybu, kluczowe wpisy logu MediaStation (`appLaunch`, `appWindowAttached`, `pageScreen`, `windowCommand ActivateWindow`, `systemResumed`, `powerSignal`), znaczniki i przy każdym znaczniku fragment ±10 s z próbek, logu MediaStation, zdarzeń Windows, logu Edge, kroków próby i zdarzeń CDP oraz ścieżkę ETL z nazwą znacznika WPR.

Dowód (ran on UM760):
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -SelfTest` → exit 0, 88 asercji `ok`, w tym: argumenty Edge równe `BuildArguments` wyliczonemu ze źródła `BrowserLaunch.cs` (element po elemencie, z `InitialUrl`), skrypt strony równy złotym napisom `BrowserHostTests.Launch.cs` oraz szablon, kolejność kluczy configu i stałe (`__msPageConfig`, `__msBridge`, `__msDeliver`) zgodne ze źródłami, warunki wstępne wszystkich wariantów, wykrywanie ramki głównej w zdarzeniach CDP, okno ±10 s, parsowanie znaczników i próbek, zmiany trybu, raport z krokami i zdarzeniami CDP.
- Mutacja: kopia skryptu bez `--kiosk` w kopii `BuildArguments` i ze spacją w nagłówku skryptu strony → 6 × `FAIL`, exit 1.
- Smoke bez administratora i bez Netflixa (własny `-Root`, profil i port 9299 w `%TEMP%`, `-ExtraEdgeArgs '--headless=new'`, `-StartUrl data:...`, więc bez okna na ekranie): agent `ready` po ok. 1 s, próbka co ok. 1,05 s (`DELL P2415Q|dp|3840x2160|60.00Hz|avail=True|hdr=True/False|bpc=8`, WMI `active=True`); dwa wstrzyknięte Scroll Lock → 2 wpisy `ScrollLock/zanik` w `markers.jsonl`, pierwszy plan ten sam przed i po (hwnd 196992) — kryterium akceptacji 1 na poziomie narzędzia; próba `d`: `Runtime.addBinding`, `Page.enable`, `Page.addScriptToEvaluateOnNewDocument`, `Browser.getVersion` (Edg/157.0.4341.42), `Page.reload` z wynikiem, `Runtime.bindingCalled` (hello PageRuntime, więc skrypt strony działa), 1 odświeżenie bindingu po nawigacji ramki głównej, `trial-<n>-gpu.json` (AMD Radeon 760M, 32.0.32015.7029), Edge zamknięty (0 procesów profilu); próba `b` tak samo bez CDP; zimny przebieg `d` przez `-ColdRun` z uzbrojonym plikiem (`arm-cold.json.taken`, `start cold`); odmowy z kodem 2: `c` bez MediaStation, `a-cold` przez `-Trial`, `a` z `-ExtraEdgeArgs`, powtórzony numer, `-ArmCold -Kind a-warm`, brak zadania Cold; `-Report` próby bez plików → 1, z plikami → 0 z fragmentami ±10 s; `-ArmCold` zapisuje płaską listę `extra`.
- Nie sprawdzone tutaj, bo wymaga użytkownika albo jego ekranu: WPR (bez administratora `wpr -start GPU -filemode` → `0xc5585011`; agent zadania działa z najwyższymi uprawnieniami), `-Install`/`-Uninstall` (okno UAC na ekranie użytkownika), wykrycie prawdziwego okna kiosku i aktywacja `c` (zabiera pierwszy plan), start MediaStation w `a`/`c`. Pierwsza próba każdego wariantu w serii sprawdza je w krokach `edgeWindow`, `activate` i `wpr`.

### Tabela prób

Plan serii z chwili zbudowania narzędzia (zastąpiony przez Decisions; przebieg w „Stan serii” i w tabeli). Pierwotna kolejność: `-Install`; A (`-ArmCold -Kind a` + restart ≥ 5, `-Trial -Kind a-warm` ≥ 10, `-Trial -Kind a-wake` ≥ 5); potem `-ArmCold -Kind b` ≥ 5, potem c i d (≥ 5 zimnych każdy); `-Report -Number n` po każdym zaniku; `-Uninstall` na końcu. Numery prób rosną w całej serii (powtórzony numer daje kod 2). Po zmianie skryptu w repo `-Install` jeszcze raz, bo zadania uruchamiają kopię z `%ProgramData%\MediaStation-Bug23\bin` (od `5c4f8ee`; serie 1–6 szły jeszcze z `bug23\bin`).

#### Stan serii (wznowienie po restarcie)

- 2026-11-07 11:25Z (ran on UM760): publish Release w worktree 12:22 lokalnie (`src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`, kod produktu = `baseline_revision`), `-SelfTest` exit 0, `-Install` exit 0 (zadania `MediaStation-Bug23Agent` i `MediaStation-Bug23Cold`, agent pid 10276 elevated, próbka rc 0), próba WPR przez agenta: `wpr-start` ok, `wpr-cancel` ok. Uzbrojona próba 1 (`a-cold`, 180 s, `cmd\arm-cold.json` armedUtc 11:25:39Z). Następny krok: restart („Uruchom ponownie”), użytkownik po zalogowaniu startuje Netflixa z kafelka i pisze „wznów” z opisem; agent potem: `-Report -Number 1`, wiersz w tabeli, uzbrojenie próby 2 (`-ArmCold -Kind a -Number 2`). Ślad: `%LOCALAPPDATA%\MediaStation\bug23\` (`trials.jsonl`, `markers.jsonl`, `samples-20261107.jsonl`, `wpr\trial-1.etl`, `trial-1-*`).

- 2026-11-07 11:45Z (ran on UM760): próba 1 (A zimny) zapisana w tabeli, objaw raz. Odczyt `wpr\trial-1.etl` przez `Get-WinEvent -Path` nie skończył się w 10 min (ślad do analizy po serii). Uzbrojona próba 2 (`b`, zimny, 180 s, `-ExtraEdgeArgs --enable-logging`, armedUtc 11:45:32Z). Następny krok: restart, po zalogowaniu Edge sam otwiera netflix.com/browse w kiosku, bez MediaStation; użytkownik wybiera profil myszą i obserwuje; potem „wznów”; agent: `-Report -Number 2`, wiersz w tabeli. Ślad: `bug23\wpr\trial-2.etl`, `trial-2-*` (w tym `trial-2-edge.log`, `trial-2-gpu.json`).

- 2026-11-07 19:29Z (ran on UM760): próby 1–4 zapisane. Decyzje użytkownika po próbie 4: pomijamy drugi ciepły start i drugie wybudzenie; obejście do sprawdzenia to monitor bezpośrednio na HDMI UM760 zamiast HDMI z huba USB-C (DP Alt Mode). Użytkownik przepiął kabel; próbka 19:29:14Z: `DELL P2415Q tech=5 (hdmi) 3840x2160@60 bpc=8`. Uzbrojona próba 5 (`a-cold`, 180 s, armedUtc 19:29:22Z). Następny krok: restart, po zalogowaniu MediaStation, OK na kafelku Netflix, obserwacja; „wznów”; potem `-Report -Number 5`, próba 6 = wybudzenie na HDMI (`-Trial -Kind a-wake -Number 6`), potem `-Uninstall` i wynik `Source conflict:`. Ślad: `bug23\wpr\trial-5.etl`, `trial-5-*`.

| Nr | Rodzaj | Wariant | Start | Czas (UTC) | Obserwacja użytkownika | Ślad (`bug23\`) | Fragment ±10 s |
|----|--------|---------|-------|------------|------------------------|-----------------|----------------|
| 1 | a-cold | A | zimny (Kernel-Boot 27 typ 0, boot 11:26:53Z; startup boost: wpis Run, 1 proces) | 11:27:22–11:30:22 | Po starcie Netflixa ekran zgasł, potem szum, po chwili wrócił sam; raz, potem 3 min odcinka bez objawu. ZANIK 11:27:38.983Z (Scroll Lock) – POWRÓT 11:27:45.625Z (Pause), ok. 6,6 s | `trials.jsonl`, `markers.jsonl`, `samples-20261107.jsonl`, `wpr\trial-1.etl`, `trial-1-mediastation.jsonl`, `trial-1-events.jsonl`, `report-1.txt` | MediaStation: `appLaunch` 11:27:29.215Z, `ActivateWindow completed` 11:27:29.819Z, `cdpConnected` 11:27:32.451Z, `pageScreen profiles` 11:27:32.872Z, OK na profilu 11:27:36.243Z, `pageActionDelivered ok` 11:27:38.642Z, **`pageScreen browse` 11:27:38.713Z**, dalej bez wpisów do 11:27:50.308Z (`action down`); próbki co ok. 1,1 s 11:27:29–11:27:55: bez zmian (`DELL P2415Q|dp|3840x2160|60.00Hz|avail=True|hdr=True/False|bpc=8`, WMI active=True), 0 zmian trybu w całej próbie; Windows: tylko DCOM 10016 (11:27:43.8Z, 11:27:44.5Z) i Edge 256 (GC rozszerzeń); log MediaStation bez warn/error. WPR: pierwsze `OPMSetProtectionLevel HDCP` 11:27:38.528Z (msedge 15548). |
| 2 | b-cold | B | zimny (Kernel-Boot 27 typ 0, boot 18:55:07Z; startup boost: wpis Run, 1 proces) | 18:55:40–18:58:43 | Ekran na chwilę zgasł i szybko wrócił, tym razem bez szumu (sam czarny ekran, potem Netflix). ZANIK 18:55:49.248Z – POWRÓT 18:55:54.331Z, ok. 5,1 s | `wpr\trial-2.etl`, `trial-2-edge.log`, `trial-2-gpu.json`, `trial-2-events.jsonl`, `report-2.txt`, `etl-trial-2-full.txt` | Edge sam (pid 5768), okno 18:55:41.386Z na pierwszym planie; `OpmCreateProtectedOutput` 18:55:46.4Z, **`OPMSetProtectionLevel HDCP` 18:55:47.977Z**, log Edge PlayReady 3000 18:55:48.716Z; 0 zmian trybu, bez TDR; MediaStation nie działał. |
| 3 | a-warm | A | ciepły (ta sama sesja Windows co próba 2, HDCP już raz uwierzytelnione; Edge próby 2 zamknięty) | 19:13:41–ok. 19:16 | Problem nie wystąpił w ogóle. | `samples-20261107.jsonl` (141 próbek od 19:13:41Z, jeden podpis `DELL P2415Q 3840x2160 60 Hz bpc 8`, WMI active), `markers.jsonl` (0 znaczników), log MediaStation pid 6824 | Bez `-Trial`: użytkownik wcisnął OK na kafelku (19:13:47.413Z) zanim agent uruchomił próbę, więc bez WPR i rekordu w `trials.jsonl`; `appLaunch` 19:13:47.520Z, `ActivateWindow` 19:13:47.773Z, `cdpConnected` 19:13:53.570Z, `pageScreen browse` 19:13:53.704Z; warn tylko `appIconMissing`. |
| 4 | a-wake | A | wybudzenie (ta sama sesja; Netflix z próby 3 otwarty na `browse`, HDCP aktywne przed uśpieniem) | 19:17:37–19:21:38 | Od razu po wybudzeniu ekran zgasł i na zmianę był czarny albo szumiał. Po kilkunastu sekundach odłączenie i podłączenie monitora bez zmian; potem Alt+F4 (zamknął Edge), znowu odłączenie i podłączenie, obraz wrócił. Bez znaczników (użytkownik nie wcisnął przy ciemnym ekranie). | `wpr\trial-4.etl`, `etl-trial-4-full.txt`, `trial-4-mediastation.jsonl`, `trial-4-summary.txt`, `samples-20261107.jsonl` | Poniżej, „Ślad WPR próby 4”. |
| 5 | a-cold | A, **HDMI bezpośrednio do UM760** | zimny (boot 19:58:03Z, typ 0 cold; startup boost: wpis Run, 1 proces) | 19:58:30–20:01:31 | Nic niepokojącego. | `wpr\trial-5.etl`, `etl-trial-5-full.txt`, `trial-5-summary.txt`, `trial-5-mediastation.jsonl` | Wyjście `DELL P2415Q|hdmi|3840x2160|60Hz|bpc=8`, target 284. `appLaunch` 19:58:44.708Z, `pageScreen profiles` 19:58:48.277Z, `browse` 19:58:50.972Z. HDCP: `OpmCreateProtectedOutput` 19:58:49.237Z, **`OPMSetProtectionLevel` 19:58:50.011Z** (pierwsze od rozruchu, jak w próbach 1 i 2), potem 326 × `OPMGetActualProtectionLevel ProtectionLevel=2 Status=0`; 0 zmian trybu, 0 znaczników, bez TDR. |
| 6 | a-wake | A, **HDMI bezpośrednio do UM760** | wybudzenie (ta sama sesja co próba 5, Netflix otwarty, HDCP aktywne) | 20:06:39–20:10:39 | „Znowu wszystko git było.” | `wpr\trial-6.etl`, `etl-trial-6-full.txt`, `trial-6-summary.txt` | Uśpienie 20:07:03.831Z, `MonitorPowerStateTransition Active=True` 20:07:44.557Z, `systemResumed` 20:07:44.675Z. HDCP: `ProtectionLevel=0` 20:07:44.841Z, jedno `Status=0xC01E051E` 20:07:47.230Z, **`OPMSetProtectionLevel` 20:07:48.208Z i od 20:07:48.213Z `ProtectionLevel=2 Status=0`**: ponowne uwierzytelnienie w ok. 3,4 s, bez nieudanych `OPMSetProtectionLevel` (w próbie 4 przez hub: 3 × `Status=-1`, 9 s z `ProtectionLevel=0`). 0 zmian trybu, 0 znaczników. |

#### Ślad WPR próby 1 (odczyt 2026-11-07)

Narzędzie odczytu: `%LOCALAPPDATA%\MediaStation\bug23\etlread\` (TraceEvent, poza repo; `Get-WinEvent -Path` nie skończył w 10 min, TraceEvent czyta 2 GB / 42 mln zdarzeń w 30 s). Wyniki: `bug23\etl-trial-1-window.txt` (11:27:30–11:27:50Z, liczniki wszystkich dostawców), `bug23\etl-trial-1-full.txt` (cała próba, zdarzenia OPM, płaszczyzn i VSync).

Fragment ±10 s wokół ZANIKU 11:27:38.983Z (Microsoft-Windows-DxgKrnl):
- 11:27:37.021–37.520Z msedge pid 1532 i 15548: `OpmCreateProtectedOutput` na `VidPnTargetId=264` (DELL, `ConnectorType=10` = DisplayPort), certyfikat, `OPMGetSupportedProtectionTypes` 0x28, potem 0x8 (HDCP).
- 11:27:38.528Z msedge pid 15548: `OPMConfigureProtectedOutput` + **`OPMSetProtectionLevel ProtectionType=8 (HDCP) ProtectionLevel=1`**, `Status=0`; to pierwsze włączenie HDCP od rozruchu. 0,185 s przed wpisem `pageScreen browse` (11:27:38.713Z w logu MediaStation; strona `browse` z banerem PlayReady już się ładuje), **0,455 s przed Scroll Lock**.
- 11:27:39–11:27:49Z: co 1 s `OPMGetActualProtectionLevel ProtectionLevel=1` (Edge pilnuje poziomu HDCP).
- Przez cały zanik (11:27:38.98–11:27:45.63Z) przerwania VSync idą bez przerwy (ostatnia luka 11:27:38.808→38.958, zwykłe wyłączenie VSync przez DWM w bezruchu), żadnej zmiany trybu, `DisplayConfigPlaneChange` ani TDR; próbki QueryDisplayConfig/WMI bez zmian. GPU wysyła obraz dalej, a ekran gaśnie: zachowanie łącza DP przy uwierzytelnianiu HDCP po stronie monitora.
- Drugie włączenie HDCP 11:27:56.470Z (`watch`, odtwarzanie odcinka) bez objawu według użytkownika: łącze było już uwierzytelnione.
- MediaStation w tym oknie nie wykonuje żadnej operacji okna ani trybu (ostatnia `ActivateWindow` 11:27:29.819Z, 9 s wcześniej); HDCP włącza CDM PlayReady w procesie Edge.

#### Ślad WPR próby 2 (wariant B, sam Edge bez MediaStation)

`bug23\etl-trial-2-full.txt` (`wpr\trial-2.etl`, 2,9 GB, 50 mln zdarzeń), log Edge `bug23\trial-2-edge.log`. Fragment ±10 s wokół ZANIKU 18:55:49.248Z:
- 18:55:46.418–47.801Z msedge pid 15220 i 15228: `OpmCreateProtectedOutput` na `VidPnTargetId=264` (DELL, DP); 18:55:48.716 lokalnie log Edge: `com.microsoft.playready.recommendation.3000` (cadmium-playercore Netflixa uruchamia PlayReady SL3000).
- 18:55:47.977Z msedge pid 15228: **`OPMConfigureProtectedOutput` + `OPMSetProtectionLevel ProtectionType=8 (HDCP)`**, pierwsze od rozruchu (boot 18:55:07Z, typ 0 cold); **1,27 s przed Scroll Lock**.
- Bez zmiany trybu (0 zmian w 176 próbkach), bez TDR, bez zdarzeń Windows poza DCOM 10016; luki VSync tylko do 1,1 s, jak w próbie 1 (DWM wyłącza VSync w bezruchu), nie przerwa wyjścia.
- Drugie włączenie HDCP 18:56:06.008Z bez objawu.
- MediaStation nie działał (0 linii logu w oknie próby).

#### Ślad WPR próby 4 (wybudzenie, zanik bez powrotu)

`bug23\etl-trial-4-full.txt` (`wpr\trial-4.etl`), log MediaStation `trial-4-mediastation.jsonl`, próbki trybu. Czas UTC:
- 19:17:38Z: Edge (Netflix z próby 3 na `browse`) trzyma HDCP: `OPMGetActualProtectionLevel` co 1 s, `ProtectionLevel=1`, `Status=0`.
- 19:18:06.021Z `MonitorPowerStateTransition Active=False` (uśpienie); 19:18:26.692Z `DdiSetPowerState` D0, 19:18:26.758Z wykrywanie połączeń (`DdiQueryConnectionChange`, target 264 `ConnectionStatus=10` = podłączony), 19:18:27.027Z `MonitorPowerStateTransition Active=True`.
- MediaStation 19:18:27.111Z `systemResumed`, `ShowShell` → `ForegroundDenied` (warn), pauza strony (`pagePauseResult paused:true`), `MinimizeWindow` Netflixa 19:18:27.272Z. Edge zostaje otwarty, jego chronione wyjście HDCP żyje.
- **19:18:27.357Z `ProtectionLevel=0`** (HDCP spadło przy ponownym trenowaniu łącza po wybudzeniu), **19:18:36.501Z znowu `ProtectionLevel=1`** (sterownik uwierzytelnił HDCP od nowa); to okno zgadza się z opisem „od razu po wybudzeniu czarny ekran na zmianę z szumem”. Bez zmiany trybu i bez TDR.
- 19:19:18.638Z odłączenie monitora (target 264 `ConnectionStatus=8`, próbka `rc=31 paths=0` 19:19:18.900Z); od 19:19:19.075Z `OPMGetActualProtectionLevel` → `Status=0xC01E051E`; 19:19:21.127Z system niszczy chronione wyjścia Edge.
- 19:19:23.525Z podłączenie, 19:19:23.678Z `SetDisplayMode 3840x2160@60`, 19:19:23.845Z monitor aktywny. **Edge od razu (19:19:24.369Z) tworzy nowe chronione wyjście; `OPMSetProtectionLevel HDCP` 3 razy `Status=-1` (19:19:25.581Z, 26.798Z, 28.006Z), czwarty raz 19:19:28.121Z `Status=0`**; użytkownik: „bez zmian”, ekran dalej ciemny.
- 19:19:44.346Z Alt+F4: `cdpClosed`, 19:19:44.507Z `OPMDestroyProtectedOutput` (Edge zwalnia HDCP), 19:19:44.638Z `processExited`, MediaStation `ShowShell` completed.
- 19:19:51.954Z odłączenie, 19:19:55.465Z podłączenie, 19:19:55.616Z `SetDisplayMode`, 19:19:55.781Z monitor aktywny, bez żądania HDCP: obraz wraca.

Korekta połączenia (użytkownik, 2026-11-07, po próbie 4): DELL P2415Q jest podłączony kablem HDMI do huba USB-C, a hub do portu USB-C UM760. Windows widzi więc wyjście DisplayPort (DP Alt Mode, `ConnectorType=10`, `OutputTechnology dp`), a sygnał na HDMI zamienia konwerter DP→HDMI w hubie; HDCP uwierzytelnia się przez ten konwerter. Wszystkie „łącze DP” w tym planie oznaczają łącze GPU ↔ hub. Wcześniejszy zapis „DELL po DisplayPort” pochodził z ticketu i nie był sprawdzony.

Wniosek z próby 4: ekran pozostaje ciemny, dopóki Edge żąda HDCP na łączu DP do DELL P2415Q po wybudzeniu (także po ponownym podłączeniu monitora); obraz wraca dopiero, gdy żaden proces nie żąda HDCP. MediaStation nie zmienia trybu ani łącza; jego udział to tylko to, że po wybudzeniu Edge z Netflixem zostaje otwarty (pauza i minimalizacja okna, AD-10).

Wniosek po próbach 1 i 2: zanik pojawia się przy pierwszym od rozruchu włączeniu HDCP na wyjściu DP do DELL P2415Q przez CDM PlayReady w Edge, z MediaStation i bez niego, przy tej samej linii poleceń Edge. Ścieżka MediaStation (shell, CDP, skrypt strony, aktywacja okna) nie jest potrzebna do objawu. (Zastąpione przez „Wynik”.) Pierwotny wstępny wniosek: zanik to uwierzytelnianie HDCP na łączu DP przy pierwszym odtworzeniu treści PlayReady od rozruchu (albo od wybudzenia, gdy łącze trenuje się od nowa), nie ścieżka MediaStation. Próba 2 (B, sam Edge) ma ten sam start zwiastuna na `browse`.

### Wynik

Werdykt kryterium 1 (2026-11-07, ran on UM760, 6 prób; liczby skrócone decyzjami użytkownika w Decisions i Plan Change Log): przyczyna leży poza MediaStation, ścieżka kryterium 4. Kryteria 2 i 3 nie dotyczą.

Source conflict: ticket i hipoteza zakładały połączenie „DELL P2415Q po DisplayPort” i szukały przyczyny w ścieżce startu MediaStation. Dowód z serii:
- Monitor był podłączony kablem HDMI do huba USB-C, a hub do USB-C UM760 (DP Alt Mode; Windows widzi wyjście DP, `ConnectorType=10`, target 264). Zanik zaczyna się przy włączeniu HDCP przez CDM PlayReady w Edge (`OPMSetProtectionLevel ProtectionType=8`, DxgKrnl): próba 1 (A zimny) 0,46 s, próba 2 (B: sam Edge, bez MediaStation) 1,27 s przed znacznikiem zaniku; oba razy pierwsze HDCP od rozruchu, przy ciągłym VSync, bez zmiany trybu i bez TDR, a MediaStation (próba 1) w tym oknie nie wykonuje operacji okna ani trybu.
- Ciepły start w tej samej sesji (próba 3, HDCP już uwierzytelnione): bez objawu.
- Wybudzenie przez hub (próba 4): HDCP spada do 0 i wraca po 9 s, potem po ponownym podłączeniu monitora 3 × nieudane `OPMSetProtectionLevel` (`Status=-1`), ekran ciemny, dopóki Edge żąda HDCP; obraz wraca dopiero po zamknięciu Edge (zwolnienie chronionego wyjścia) i ponownym podłączeniu. To jest wariant „nie wraca, aż do odłączenia monitora” z ticketu.
- Monitor bezpośrednio na HDMI UM760 (target 284, `hdmi`): zimny start (próba 5) i wybudzenie (próba 6) bez objawu; HDCP włącza się w tych samych chwilach, a po wybudzeniu uwierzytelnia się ponownie w ok. 3,4 s bez nieudanych prób.
- Obserwacja: bezpośrednio na HDMI `OPMGetActualProtectionLevel` daje `ProtectionLevel=2`, przez hub zawsze `1`; możliwe, że to różne wersje HDCP (2.x wprost, 1.x przez konwerter), niesprawdzone. Siła dowodu: hub 4 próby (3 z objawem), HDMI wprost 2 próby bez objawu; bez kontroli A-B-A (powrót na hub), bez innego huba lub kabla; czytnik śladu (`bug23\etlread\`) jest poza repo.
- Przyczyna: uwierzytelnianie HDCP przez konwerter DP→HDMI w hubie USB-C (łącze Radeon 760M DP Alt Mode ↔ hub ↔ DELL P2415Q). Ścieżka MediaStation (shell, CDP, skrypt strony, aktywacja okna) nie jest do objawu potrzebna (próba 2).

Obejście dla użytkownika: podłączyć monitor albo TV bezpośrednio do portu HDMI UM760 (albo do DisplayPort bez konwertera), nie przez hub USB-C z wyjściem HDMI. Gdy obraz zgaśnie i nie wraca przy połączeniu przez hub: zamknąć Netflixa (Home albo Alt+F4), potem odłączyć i podłączyć kabel monitora.

Do kolejnego odbioru (S6, S38 na UM760): ekran bezpośrednio na HDMI UM760; zapisać połączenie w dowodzie P0.5 (sam „monitor Dell” nie wystarcza).

Dla Sofii (Notes ticketu i epiki): dowód i obejście powyżej; korekta „DELL po DisplayPort” → „HDMI przez hub USB-C”; DW-59 rozstrzygnięty tym samym. Sprzątanie (2026-11-07 20:32Z, ran on UM760): `tools/bug23-monitor.ps1 -Uninstall` exit 0 (drugie okno UAC, pierwsze anulowane), `Get-ScheduledTask MediaStation-Bug23*` puste, `wpr -status`: „WPR is not recording”; dane zostają w `%LOCALAPPDATA%\MediaStation\bug23\` (ślady ETL ok. 14 GB, do usunięcia ręcznie, gdy nie będą potrzebne).

Ewentualne złagodzenie w produkcie (np. po `systemResumed` zwalniać chronione wyjście Edge, gdy obraz nie wraca) to osobna decyzja, nie część tego ticketu.

## Plan Change Log

- 2026-11-07 (auto): B, C i D startują Edge z elementami `BuildArguments` w tej samej kolejności (profil, port 9224, `--no-first-run`, `--no-default-browser-check`, `--autoplay-policy=no-user-gesture-required`, `--kiosk`), ale ostatni element to `startUrl` drivera (`https://www.netflix.com/browse` z `page\drivers\netflix\manifest.json` obok `MediaStation.exe`) zamiast `InitialUrl` (`about:blank`); `--log-file` i `-ExtraEdgeArgs` stoją przed adresem. Powód: macierz każe B i C działać bez CDP, a produkt opuszcza `about:blank` tylko przez `Page.navigate` po CDP; okno `--kiosk` nie ma paska adresu, więc B i C zostałyby na pustej stronie bez Netflixa. D to B z metodami hosta i `Page.reload` („przeładowanie strony” z macierzy), więc skrypt strony działa na dokumencie Netflixa. Jedyna różnica linii poleceń wobec A to ten adres; dla A–B znaczy to: A otwiera Netflixa nawigacją CDP, B z linii poleceń.
- 2026-11-07 (auto): C aktywuje okno z procesu skryptu, a nie z procesu MediaStation, który w produkcie ma pierwszy plan; `SetForegroundWindow` wprost może więc nie przejść i zadziała Alt albo `AttachThreadInput` (ta sama kolejność co `TakeForeground`, Alt ze znacznikiem wstrzyknięcia MediaStation `0x4D530001`). Użyta ścieżka (`direct`, `alt`, `attached`) i pierwszy plan po niej są w kroku `activate`. Oczekiwanie na zminimalizowanie (`WaitForPostedMinimize`) pominięte: skrypt niczego nie minimalizuje.
- 2026-11-07 (auto): D trzyma jedną sesję CDP przez całą próbę i po każdej nawigacji ramki głównej dodaje binding jeszcze raz, jak host; na wiadomości strony (`Runtime.bindingCalled`) nie odpowiada (host odpowiada przez `__msDeliver`), tylko zapisuje je w `trial-<n>-cdp.jsonl`. Plan żąda podpięcia z metodami hosta i skryptu strony, nie protokołu MediaStation.
- 2026-11-07 (auto): `-Seconds` liczy się od końca przygotowania próby (start MediaStation i shell w c zimnym, okno Edge, CDP), żeby użytkownik dostał pełny czas; rekord `start` ma czas przed startem procesów.
- 2026-11-07 (auto): `-StartUrl` (zastępuje `startUrl` drivera) służy tylko do smoke narzędzia z własnym `-Root`, `-ProfileDir` i `-CdpPort`; w seriach nie używać.

## Review Triage Log

Przegląd 1 (2026-11-07, `bmad-build` krok 4, soczewki blind-hunter, edge-case-hunter, verification-gap, intent-alignment; diff od `baseline_revision`). Liczniki: high 0, medium 3, low 16, false 2, maybe-false 0.

| Uwaga | Werdykt | Trasa | Dowód / działanie |
|---|---|---|---|
| ColdRun bez restartu albo bez gotowego agenta zostawia WPR uruchomiony przez agenta (arm-cold) | medium | patch | Agent startuje WPR przy starcie, gdy jest `arm-cold.json` (`Invoke-AgentMode`); ścieżki `notStarted` w `Invoke-ColdRun` nie wysyłają `wpr-cancel`; ślad rośnie ok. 1 GB/min. Poprawka: best-effort `wpr-cancel` w obu ścieżkach. |
| `wpr-save` przyjmuje dowolną ścieżkę z folderu `cmd` zapisywalnego przez użytkownika | medium | patch | Agent z najwyższymi uprawnieniami podaje `$command.path` do `wpr -stop`. Poprawka: ścieżka tylko w `bug23\wpr`, `.etl`. |
| Zadanie z najwyższymi uprawnieniami uruchamia skrypt z `%LOCALAPPDATA%` (zapisywalny przez użytkownika) | medium | patch | `-Install` kopiuje do `bug23\bin` i rejestruje `RunLevel Highest`. Poprawka: kopia w folderze tylko dla administratora, usuwana w `-Uninstall`. Zadania już wyrejestrowane 20:32Z. |
| `-Uninstall` kończy się kodem 0 mimo nagrywającego WPR | low | patch | Kod wyjścia patrzy tylko na zadania i `ok`; poprawka jednowierszowa (sprawdzić `wprStatus`). |
| Self-test „marker window clipped” nie wchodzi w gałąź przycinania (verification-gap) | low | patch | Pre-verified: trial 2 na t0+300 s jest za 120-sekundowym ogonem. Poprawka: przesunąć fixture i dodać asercje przycięcia z obu stron. |
| Ścieżka danych z bajtem 0x08 zamiast `\b` | low | odrzucone (edycja planu) | Poprawione we własnych Implementation Notes jako korekta zapisu. |
| Kolejność: HDCP 0,185 s przed `pageScreen browse`, nie po | low | odrzucone (edycja planu) | Poprawione w Implementation Notes. |
| Brak wpisów Plan Change Log o zmianach serii | low | odrzucone (edycja planu) | Zmiany serii są decyzjami użytkownika w Decisions (frozen); Plan Change Log służy krokowi 4. |
| AC 2 (≥ 15 + ≥ 15, fragment ±10 s przy każdym zaniku) nie spełnione dosłownie; próba 3 bez rekordu `trials.jsonl`, próba 4 bez znacznika | low | odrzucone (edycja planu) | Liczby skrócone decyzjami użytkownika (Decisions); braki dowodu próby 3 i 4 opisane w tabeli; zgłaszam w prezentacji i handoffie. |
| Nieaktualny tekst „Serie nie zaczęte”, niezaznaczone wnioski wstępne | low | odrzucone (edycja planu) | Oznaczone w Implementation Notes jako zastąpione. |
| Przyczyna na n = 1–2, `ProtectionLevel` 2 wprost vs 1 przez hub nieomówione, czytnik ETL poza repo | low | odrzucone (edycja planu) | Dopisane w „Wynik” jako siła dowodu i obserwacja. |
| Brak follow-upu dla wybudzenia w produkcie | low | odrzucone (edycja planu) | Jest w „Wynik” jako osobna decyzja dla Build leada/Sofii; powtórzone w handoffie. |
| Frozen „nie usuwać `hitl: true`” sprzeczne z AGENTS.md | false | odrzucone | Brief: wyjątek z decyzji użytkownika 2026-11-07, flaga zostaje. |
| `-Trial -Kind a-cold` w treści zadania odmawia | low | odrzucone (edycja planu) | Zimny A tylko przez `-ArmCold`; zachowanie zamierzone, opisane w nagłówku skryptu. |
| Rekord `start` bez stanu „Netflix otwarty” | low | odrzucone | Mało prawdopodobne w użyciu; stan w kolumnie Start tabeli. |
| Timeout klienta `wpr-start` = timeout agenta | low | odrzucone | Rzadkie, poprawka dodaje logikę. |
| `wpr-start` w trakcie zapisu | low | odrzucone | `-Trial` czeka na zapis przed wyjściem; nakładanie tylko przy równoległych próbach. |
| Ponowne `-Install` przy działającym agencie zostawia stary kod | low | odrzucone | Seria zakończona; dodałoby krok zatrzymania. |
| `Stop-Process` po pid z nieaktualnego statusu | low | odrzucone | Wymaga nieaktualnego statusu i ponownego użycia pid; dodałoby sprawdzenie. |
| `a-wake`: czas próby liczony z czasem uśpienia | low | odrzucone | Próby 4 i 6 zebrały pełne okno po wybudzeniu. |
| `-ArmCold` nie zapisuje `-ProfileDir`, `-CdpPort`, `-StartUrl` | low | odrzucone | Dotyczy tylko smoke narzędzia; dodałoby pola. |
| Zimny `c`: MediaStation zostaje po porażce | low | odrzucone | `c` nie uruchamiany; dodałoby gałąź. |
| `LastBootUpTime` null | low | odrzucone | Nie wystąpiło; dodałoby gałąź. |
| Cichy błąd zapisu znacznika | low | odrzucone | 20 prób; dodałoby ścieżkę błędu. |
| Znaczniki na ekranie blokady | low | odrzucone | Brak ekranu blokady po wybudzeniu w próbach. |
| `wpr -marker` blokuje pętlę próbek | low | odrzucone | Próbki próby 1 przy znaczniku co 1,17 s. |
| Cudzysłów z końcowym `\` w argumencie | low | odrzucone | Ścieżki bez spacji z końcowym `\`. |
| UAC z innym kontem administratora | false | odrzucone | Użytkownik jest administratorem tej sesji; zadania działały przy jego logowaniu. |
| Linie logu Edge na przełomie roku | low | odrzucone | Mało prawdopodobne; dodałoby gałąź. |
| Okno awaryjne `Get-Trial` bez rekordu `stop` | low | odrzucone | Wszystkie próby z narzędzia mają `stop`. |

Poprawki patch: commit `5c4f8ee` (implementer wznowiony). Weryfikacja po poprawkach (ran on UM760, 2026-11-07): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -SelfTest` exit 0, 97 asercji `ok`; mutacja (usunięte dwie linie przycinania okna) daje 6 × FAIL. Zmiany `-Install`/`-Uninstall`/agenta sprawdzone tylko w self-teście (wymagają podniesienia). Nic nie odroczone do `deferred-work.md`.

### 2026-11-07 — Review pass

Przegląd uzupełniający (`bmad-build-auto`, follow-up pass na planie `built`, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`). Soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment; diff od `baseline_revision` do `f8320b09c2e7377259d3d64f716022dabd1b804e`.

- verdicts: 40 findings — high 0, medium 3, low 34, false 3, maybe-false 0
- findings:
  - `[medium]` `[patch]` (blind-hunter) `Invoke-TrialRun`: wyjątek, Ctrl+C albo wyjście po `wpr-start` bez `try/finally` zostawia WPR agenta nagrywający (ok. 1 GB/min) — potwierdzone: między `wpr-start` a `wpr-save` nic nie anuluje sesji poza `Stop-FailedTrial`. Poprawka: `Invoke-TrialRun` to teraz otoczka z `try/finally` wokół `Invoke-TrialSteps`; flaga `$script:TrialWprOpen` (cold od startu, inaczej po udanym `wpr-start`, zerowana po udanym zapisie i w `Stop-FailedTrial`) i `wpr-cancel` w `finally`.
  - `[low]` `[reject]` (blind-hunter) `Invoke-AgentCommand` po timeoucie zostawia `*.cmd.json`, a stare polecenia wykona następny agent — prawdziwe, ale wymaga agenta, który nie odpowie w 20–60 s i wróci później; usunięcie pliku po timeoucie zepsułoby celowe późne `wpr-cancel` z `Invoke-ColdRun` (komentarz przy nim).
  - `[low]` `[reject]` (blind-hunter) nieudane `wpr -stop`/`-cancel` i tak ustawia `wprRunning = $false` — w 6 próbach nie wystąpiło; `-Uninstall` anuluje bezwarunkowo i sprawdza `wpr -status`; poprawka wymaga dodatkowego zapytania o stan.
  - `[low]` `[reject]` (blind-hunter) agent przed pierwszym statusem robi `wpr -cancel` (≤ 30 s) i `wpr -start` (≤ 60 s), a ColdRun czeka 60 s; synchroniczne WPR wstrzymuje heartbeat — zimne próby 1, 2 i 5 dostały `ready` w oknie; poprawka zmienia regułę 60 s z macierzy albo znaczenie `ready`.
  - `[low]` `[reject]` (blind-hunter) ponowne `-Install` nie przeładowuje działającego agenta (mutex), a plan opisuje taką procedurę — carried: wiersz przeglądu 1 „Ponowne `-Install` przy działającym agencie zostawia stary kod”; część o planie to edycja planu.
  - `[low]` `[patch]` (blind-hunter) `icacls /inheritance:r /grant:r` nie zmienia właściciela; folder założony wcześniej przez użytkownika zostaje jego (WRITE_DAC) — potwierdzone. Poprawka: `icacls /setowner *S-1-5-32-544 /T /Q` z kontrolą kodu wyjścia przed nadaniem uprawnień.
  - `[low]` `[reject]` (blind-hunter) kod po `5c4f8ee` nigdy nie działał na żywo; stara kopia w `bug23\bin` zostaje — część pierwsza bez maszyny z użytkownikiem nie do uzupełnienia, zapisana jako ograniczenie w Auto Run Result; stara kopia leży w `bug23\`, które plan zostawia jako dane do ręcznego usunięcia, i żadne zadanie jej nie wskazuje.
  - `[low]` `[reject]` (blind-hunter) `-Report` podaje tylko ścieżkę ETL, rozstrzygający dowód z czytnika poza repo — carried: wiersz przeglądu 1 „czytnik ETL poza repo”.
  - `[low]` `[reject]` (blind-hunter) „Wynik” nie tłumaczy zimnego startu z ticketu bez powrotu, zaczętego na ekranie profili, oraz ciemnego ekranu w próbie 4 mimo `ProtectionLevel=1` od 19:18:36Z — pierwsza część prawdziwa (seria nie odtworzyła zimnego startu bez powrotu ani zaniku na `profiles`; plan przypisuje wariant „nie wraca” próbie 4, czyli wybudzeniu), zapisana jako ograniczenie w Auto Run Result; druga nie jest sprzecznością: Edge żądał HDCP przez cały ciemny odcinek, co zgadza się z „ekran ciemny, dopóki Edge żąda HDCP”. Poprawka byłaby edycją planu.
  - `[low]` `[reject]` (blind-hunter) DW-59 nazwany rozstrzygniętym za wcześnie (S38 na TV, połączenie TV nieznane), los zmiany `6a6504e` z bugu 18 nieomówiony — prawdziwe; decyzja Sofii, poprawka byłaby edycją planu; w handoffie pod Open.
  - `[low]` `[reject]` (blind-hunter) otwarte follow-upy bez właściciela i wpisu DW (złagodzenie w produkcie, A-B-A, poziom HDCP 1 vs 2, 14 GB ETL) — złagodzenie w produkcie carried (wiersz przeglądu 1 „Brak follow-upu dla wybudzenia w produkcie”); reszta to wpisy rejestru i Notes, które według briefu robi Sofia; w handoffie pod Open.
  - `[low]` `[reject]` (blind-hunter) `Get-BootInfo` nie sprawdza, że zdarzenie Kernel-Boot 27 jest z bieżącego rozruchu, a ColdRun zapisuje `start = cold` także przy Fast Startup — Kernel-Boot 27 powstaje przy każdym rozruchu, więc najnowsze jest bieżące; rekord `start` niesie `boot.bootTypeName`, więc start z Fast Startup jest widoczny; poprawka dodaje gałąź.
  - `[low]` `[reject]` (blind-hunter) self-test mapuje `ProfileArgument`/`DebuggingPortArgument` po nazwie, bez treści helperów w `BrowserLaunch.cs` — prawdziwe, ale zmiana formatu tych dwóch helperów jest mało prawdopodobna, a poprawka wymaga parsowania ich ciał.
  - `[low]` `[reject]` (blind-hunter) pola statusu planu i treść zadań 3–4 nieaktualne — `status: in-review` ustawia ten przegląd (status końcowy zapisuje Finalize); treść zadań to edycja planu, liczby zmieniły Decisions.
  - `[low]` `[patch]` (blind-hunter) nagłówek mówi „2 = próba nie mogła ruszyć”, a `-Install` też kończy się 2; `wpr-save` w trakcie zapisu odpowiada „WPR is not recording” — potwierdzone. Poprawka: nagłówek wymienia `-Install`; osobna odpowiedź `a save is running`.
  - `[false]` `[reject]` (blind-hunter) zapasowe ścieżki od `$PSScriptRoot` po cichu zawodzą w kopii z `%ProgramData%` — ColdRun bierze `MediaStation.exe` z pliku uzbrojenia, rozwiązany w repo przy `-ArmCold`; brak manifestu trafia do `problems` z domyślnym `startUrl`, więc nie po cichu.
  - `[medium]` `[patch]` (edge-case-hunter) to samo co pierwszy wiersz: przerwanie `Invoke-TrialRun` po udanym `wpr-start` — ta sama poprawka (`try/finally`, `$script:TrialWprOpen`).
  - `[medium]` `[patch]` (edge-case-hunter) zimna próba z gotowym agentem, odrzucona przez warunki wstępne, blokadę albo powtórzony numer, zostawia WPR uruchomiony przez agenta z pliku uzbrojenia — potwierdzone (wyjścia przed `wpr-start`). Ta sama poprawka: w zimnej próbie flaga jest ustawiona od startu. Smoke: odrzucony zimny przebieg kończy się kodem 2 i zostawia `wpr-cancel`.
  - `[low]` `[patch]` (edge-case-hunter) `id` polecenia z `..\` pozwala podniesionemu agentowi zapisać `*.done.json` poza `cmd\` — potwierdzone (`Join-Path` z `$command.id`). Poprawka: agent przyjmuje tylko `id` w formie z `Invoke-AgentCommand` (`^[0-9]{17}-[0-9a-f]{6}$`), inne odrzuca z wpisem w `agent.log`.
  - `[low]` `[reject]` (edge-case-hunter) junction w `wpr\` omija tekstowe sprawdzenie `Test-WprSavePath` — prawdziwe, ale wymaga kodu działającego już jako użytkownik, a zadania są wyrejestrowane; poprawka wymaga kontroli punktów ponownej analizy na ścieżce.
  - `[low]` `[patch]` (edge-case-hunter) właściciel folderu `%ProgramData%\MediaStation-Bug23` — ta sama poprawka co wyżej (`/setowner`).
  - `[low]` `[reject]` (edge-case-hunter) nieudane `wpr -stop`/`-cancel` zeruje `wprRunning` — jak wyżej.
  - `[low]` `[reject]` (edge-case-hunter) pozostawiony `*.cmd.json` po timeoucie — jak wyżej.
  - `[low]` `[reject]` (edge-case-hunter) WPR przed pierwszym statusem przekracza okno 60 s ColdRun — jak wyżej.
  - `[low]` `[patch]` (edge-case-hunter) `outputTechnology` OTHER to `uint` 4294967295, a klucz `'-1'` nigdy nie pasuje — potwierdzone (`public uint Tech`). Poprawka: klucz `'4294967295' = 'other'`.
  - `[low]` `[reject]` (edge-case-hunter) treść zadania 1 podaje `-Trial -Kind a-cold`, a skrypt odmawia — carried: wiersz przeglądu 1 „`-Trial -Kind a-cold` w treści zadania odmawia”.
  - `[low]` `[reject]` (verification-gap, pre-verified) werdykt `-Uninstall` (`wprStatus`) nie ma testu — prawdziwe; regresja wymaga późniejszej edycji tych dwóch linii, a poprawka to wydzielenie helpera z testami; korekta zdania planu „sprawdzone w self-teście” w Auto Run Result.
  - `[low]` `[reject]` (verification-gap, pre-verified) ścieżki `wpr-cancel` w `Invoke-ColdRun` bez testu — prawdziwe; test w self-teście wymagałby procesu potomnego; w tym przeglądzie oba przebiegi sprawdzone jednorazowym smoke (Auto Run Result).
  - `[low]` `[reject]` (verification-gap) junction w `wpr\` — jak wyżej.
  - `[low]` `[patch]` (verification-gap) właściciel folderu instalacji — ta sama poprawka (`/setowner`).
  - `[low]` `[reject]` (verification-gap) stary `wpr-cancel` z ColdRun skasuje ślad od zalogowania przy następnym uzbrojeniu — jak wyżej (pozostawiony `*.cmd.json`).
  - `[low]` `[reject]` (intent-alignment) rozstrzygający dowód poza diffem (czytnik TraceEvent) — carried: wiersz przeglądu 1 „czytnik ETL poza repo”.
  - `[low]` `[reject]` (intent-alignment) wysłane narzędzie to nie to, które dało dowód; self-test nie uruchamia `-Install`, `-Uninstall`, agenta ani ColdRun — prawdziwe, jak wiersz „kod po `5c4f8ee`”; ograniczenie w Auto Run Result.
  - `[low]` `[reject]` (intent-alignment) wiersze macierzy nigdy nieuruchomione (C, brak `ready`, D bez CDP) — C i D odpadły decyzją użytkownika; uruchomienie wymaga żywej maszyny.
  - `[low]` `[reject]` (intent-alignment) macierz pisze `-Kind warm`, skrypt przyjmuje `a-warm` — błąd `ValidateSet` podaje poprawne nazwy, zadanie 1 i nagłówek używają `a-warm`; alias wymagałby mapowania.
  - `[low]` `[reject]` (intent-alignment) wybudzenie przypisane hubowi na jednej próbie na połączenie, bez B przy wybudzeniu — carried: wiersz przeglądu 1 „Przyczyna na n = 1–2”.
  - `[low]` `[reject]` (intent-alignment) AC 2 niespełnione (próba 3 bez rekordu, próba 4 bez znacznika) — carried: wiersz przeglądu 1 o AC 2.
  - `[false]` `[reject]` (intent-alignment) reinterpretacja „DP” w Problemie — to sama treść `Source conflict:`, której wymaga kryterium 4; nie zła sytuacja.
  - `[false]` `[reject]` (intent-alignment) `hitl` sprzeczne z AGENTS.md — carried: wiersz przeglądu 1 (wyjątek z decyzji użytkownika 2026-11-07).
  - `[low]` `[reject]` (intent-alignment) akapit „Dla Sofii” pomija zmianę liczb kryterium 1, której żądają Decisions — prawdziwe; poprawka byłaby edycją planu; w handoffie pod Open.

## Design Notes

Monitoring działa osobno od sterowania: WPR i start przy logowaniu potrzebują administratora, a MediaStation i msedge startują bez podniesienia, jak w produkcie; komunikacja przez pliki w `bug23\cmd\`, bez portów. Znaczniki przez `GetAsyncKeyState`, bez przejęcia fokusu: pilot podczas Netflixa działa na stronie, więc nie nadaje się na znacznik (inaczej niż `A wait` w odbiorze). Zimny start to „Uruchom ponownie”, nie „Zamknij” (Fast Startup omija pełny rozruch); próba zapisuje rodzaj startu i stan startup boost.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -SelfTest` -- expected: exit 0
- `dotnet test` (gdy poprawka zmienia kod) -- expected: nowy test zielony, czerwony na `baseline_revision`

**Manual checks (if no CLI):**
- Obserwacje obrazu daje użytkownik przy UM760; agent zapisuje je z fragmentami śladu w tabeli prób.

## Auto Run Result

Przegląd uzupełniający 2026-11-07 (`bmad-build-auto`, follow-up pass, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`), bez żywej maszyny: bez MediaStation, Edge, Netflixa, `-Install`, WPR i restartów.

**Zmiana:** narzędzie diagnostyczne `tools/bug23-monitor.ps1` i plan z serią 6 prób oraz wynikiem `Source conflict:` (HDCP przez konwerter DP→HDMI w hubie USB-C; obejście: ekran wprost na HDMI UM760). Kod produktu bez zmian.

**Pliki:**
- `tools/bug23-monitor.ps1` -- ten przegląd: `Invoke-TrialRun` jako otoczka z `try/finally`, która anuluje WPR próby przy każdym wyjściu bez zapisu; `-Install` ustawia właściciela folderu instalacji na Administratorów; agent odrzuca `id` polecenia spoza formy `Invoke-AgentCommand`; klucz `other` dla `uint`; nagłówek z kodem 2 dla `-Install`; osobna odpowiedź `a save is running`.
- `<ten plan>` -- wpis triage, ten wynik, status.

**Przegląd:** 40 uwag (high 0, medium 3, low 34, false 3). Poprawione 5 wpisów: medium 1 (wyciek WPR w `Invoke-TrialRun`, 3 uwagi), low 4 (właściciel folderu, 3 uwagi; `id` polecenia; klucz `other`; kod wyjścia i komunikat). Odroczone: 0. Odrzucone: pozostałe, każda z powodem w „2026-11-07 — Review pass”.

**Rekomendacja kolejnego przeglądu:** `false` (follow-up pass bez poprawki `high`; poprawione: medium 1, low 4).

**Weryfikacja (ran on UM760):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -SelfTest` przed poprawkami i po nich: exit 0, 97 asercji `ok`, bez `FAIL`; parser PowerShell: 0 błędów; plik tylko ASCII.
- `dotnet test` (MediaStation.slnx, kod produktu = `baseline_revision`): 2711 zaliczonych, 0 niezaliczonych.
- PSScriptAnalyzer: niezainstalowany, nie dotyczy.
- Semantyka: w Windows PowerShell 5.1 `exit` w funkcji wywołanej z `try` uruchamia `finally` i zachowuje kod wyjścia (skrypt próbny: `finally ran`, exit 2).
- Smoke offline poprawionych ścieżek zimnych (własny `-Root` w `%TEMP%`, bez agenta, bez WPR i bez startu procesów): `-ColdRun` z uzbrojeniem po ostatnim rozruchu → exit 0, `notStarted` „logon without a restart”, w `cmd\` zostaje `wpr-cancel`; `-ColdRun` po rozruchu ze sztucznym statusem gotowego agenta i powtórzonym numerem → exit 2, plik uzbrojenia `.taken`, a nowe `finally` zostawia `wpr-cancel` (`id` w formie, którą przyjmuje nowa kontrola agenta).
- Nie sprawdzone tutaj (wymaga podniesienia albo żywej maszyny): `-Install` z `/setowner`, pętla agenta z kontrolą `id` i nową odpowiedzią `wpr-save`, udana próba z zapisem WPR (flaga zerowana po zapisie, bez `wpr-cancel`).

**Ograniczenia dowodu (ocena przeglądu, nie do uzupełnienia bez użytkownika przy ekranie):**
- Plan opisuje uczciwie małą liczbę prób (hub 4, w tym 3 z objawem; HDMI wprost 2 bez objawu), brak kontroli A-B-A, brak rekordu `trials.jsonl` i WPR próby 3 oraz brak znacznika próby 4. Skrócenie serii to wiążące decyzje użytkownika. Wniosek „przyczyna poza logiką MediaStation” jest uprawniony dla zimnego startu: próba 2 (B, sam Edge) ma ten sam objaw przy pierwszym `OPMSetProtectionLevel`. Przypisanie hubowi stoi na korelacji z jedną zmianą połączenia, bez powrotu na hub; to wskazanie, nie dowód wykluczający.
- Wariant z ticketu „zimny start, objaw już na ekranie profili, obraz nie wraca” (2026-11-07 09:59Z) nie został odtworzony: w seriach zanik zaczynał się przy `browse`, a „nie wraca” wystąpiło tylko po wybudzeniu (próba 4). „Wynik” utożsamia go z próbą 4; to wnioskowanie, nie obserwacja.
- Zdanie „Zmiany `-Install`/`-Uninstall`/agenta sprawdzone tylko w self-teście” jest zbyt mocne: self-test nie uruchamia `-Install`, `-Uninstall`, pętli agenta ani `Invoke-ColdRun`; obejmuje z tych zmian tylko `Test-WprSavePath`. Próby 1–6 i sprzątanie 20:32Z szły na kopii sprzed `5c4f8ee`. Kryterium 4 ticketu (sprzątanie) stoi na bezpośrednich odczytach `Get-ScheduledTask` i `wpr -status`, nie na kodzie wyjścia nowej wersji.
- Rozstrzygający odczyt DxgKrnl/OPM pochodzi z czytnika TraceEvent w `bug23\etlread\` poza repo; z repo nie da się go powtórzyć.

**Ryzyka szczątkowe:** poprawione ścieżki podniesione (`/setowner`, kontrola `id`) sprawdzone tylko przeglądem kodu i parserem; błąd `icacls` kończy `-Install` głośno (`install failed`). DW-59 i obejście nie są sprawdzone na TV (S38); połączenie TV nie jest zapisane.
