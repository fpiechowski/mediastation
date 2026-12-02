---
epic: backlog
type: acceptance-plan
machine: UM760
base_head: 82da475
created: 2026-12-02
status: planned
mode: auto
tickets: [bug-w-netflixie-podczas-odtwarzania-widac-scrollbar-przegladarki.md, story-kalibracja-zapisuje-wybrany-przycisk-klawiatura-do-input-json.md, bug-window-command-result-loss-unblocks-evaluation.md, story-wspolny-modul-skryptow-smoke-browserhost.md]
---

# Odbiór zadań z backlogu (4 tickety) na UM760: plan i scenariusz

Plan odbioru czterech zadań z `_bmad-output/backlog/`, które Backlog Lead zbudował i scalił na `master` (HEAD planu: `82da475`). Plan przygotowano na ALDER 2026-12-02 (sesja `Acceptance: backlog`, start briefu 2026-12-01; polecenie identyfikacji z `AGENTS.md` pokazuje `alder`). Odbiór wykonuje użytkownik na UM760. Sesja odbioru powtarza identyfikację maszyny w P0.1. Nazwa pliku nie ma członu maszyny, bo tak ustalił brief Backlog Leada.

Przygotowanie nie uruchamiało aplikacji, Edge ani żadnej kontroli `tools/check-*`. Wszystkie wpisy logu w asercjach pochodzą z kodu, nie z logu builda `82da475` (patrz Uwagi).

**Wybór trybu.** Plan ma `mode: auto` (pokaz z narracją, wstrzykiwane klawisze tylko tam, gdzie nie chodzi o pilota). Użytkownik może wybrać odbiór szybki (`mode: quick`): wtedy sesja odbioru pisze listę testów z tego planu, użytkownik przechodzi ją sam i podaje wyniki. Pytanie o tryb zadaje sesja odbioru na początku, nie ten plan.

## Co odbieramy

Cztery drobne zadania z backlogu. Żadne z nich nie zmienia tego, co rodzina robi na co dzień, ale każde usuwa jedną uciążliwość albo jedno ryzyko.

- **Netflix bez paska przewijania podczas oglądania.** Do tej pory na ekranie odtwarzania Netflixa przeglądarka rysowała pasek przewijania przy prawej krawędzi, widoczny pod telewizorem. Teraz MediaStation chowa go, ale tylko na ekranie odtwarzania. Przeglądanie, okno tytułu i wyszukiwanie wyglądają jak dawniej. Pasek kontrolek, panele i ramka D-pada działają tak samo. To jedyny element, który widać na ekranie. Nie wiemy jeszcze, czy pasek Netflixa należy do całej strony, czy do wewnętrznego kontenera. Tylko oglądanie na UM760 to rozstrzygnie.
- **Kalibracja pilota zapisuje wybrany przycisk.** Do tej pory przycisk Klawiatura pilota (np. przycisk asystenta) trzeba było wpisać do `input.json` ręcznie. Teraz uruchamiasz `MediaStation.exe --calibrate-input --pick-keyboard`, naciskasz przycisk, a kalibracja sama zapisuje go w `input.json` (z kopią poprzedniej wersji obok). Gdy nikt niczego nie naciśnie przez 60 s, plik zostaje bez zmian, a program kończy się osobnym kodem. Kalibracja bez nowej flagi działa jak dawniej. To pierwszy raz, gdy zapis działa z prawdziwym pilotem G20S Pro. Wcześniej sprawdzały to tylko testy.
- **Utrata wyniku polecenia okna nie blokuje ekranu.** Poprawka (DW-49) była już na `master`. Ticket tylko ją potwierdził dowodem z testów, bez zmiany kodu. Odbiór to przeczytanie dowodu i jedno uruchomienie testów. Nie ma nic do naciśnięcia.
- **Wspólny moduł skryptów smoke BrowserHost.** Osiem skryptów `tools/check-browserhost-*` miało każdy własną kopię funkcji `Get-ProfileProcesses`. Teraz jest jedna, w `tools/MediaStation.Checks.psm1`. Produkt się nie zmienia. Zmieniają się narzędzia kontroli: łatwiej je utrzymać i nie rozjadą się kopie. Do tej pory sprawdzały to tylko samotesty. Odbiór uruchamia też jeden bieg na żywo.

Dlaczego projekt tego potrzebuje: każde z czterech zadań zamyka znany punkt z backlogu (bug P3 widoczny pod telewizorem, ręczna edycja `input.json`, otwarte DW-49, powielony kod narzędzi). Ten odbiór daje na UM760 dowód, którego ALDER nie dał, bo kontrole na żywo były tam wyłączone.

Świadomie zostaje na później: zadania o numerach 26, 27 i 28 (nie zbudowane, poza tym planem), okno lub dźwięk w trybie kalibracji, zapis innych akcji niż Klawiatura, ukrywanie pasków przewijania innych usług.

Zatwierdzenie zobowiązuje projekt do trzech rzeczy: reguła `scrollbar-width: none` zostaje w sterowniku Netflixa tylko dla adresu `/watch`; kody wyjścia kalibracji 17 (brak naciśnięcia) i 18 (zapis nieudany) są stałe; `Get-ProfileProcesses` ma jedną definicję w module. Jeśli któryś punkt zawiedzie, trafia do Sofii (`bmad-agent-po`) jako nowe zadanie w backlogu. Odbiór niczego nie zamyka. Kończy go `verdict` w tym planie.

Decyzje `(auto)`, które użytkownik może tu odwrócić:

- id 4: flaga `hitl` zdjęta (nikt nie zdecydował, że buduje to z użytkownikiem). Komunikat dla osoby przy pilocie to wpis w logu, bez okna i dźwięku. Kody wyjścia to 17 i 18.
- id 15: zamknięte na dowodzie, bez zmiany kodu.
- id 21: `check-checks-module.ps1` przyjęty z jednym czerwonym wierszem `fetch-interceptor-live`, który jest czerwony także na bazie `7a145fb` (headless Edge kończy się od razu na ALDER).

## Pokaz (agenda odbioru)

Pokaz ma cztery części. Trwa około godziny, a bieg na żywo w części 4 (S15) może zająć dłużej. W części 1 i 2 użytkownik używa pilota G20S Pro. W części 3 i 4 patrzy tylko na wyniki. Wszystkie wiersze `agent` idą bez prezentacji.

1. **Netflix bez paska przewijania** (S1–S5). *Co to daje:* oglądanie na telewizorze bez brzydkiego paska przy prawej krawędzi. *Zaproszenie:* „Otwórz Netflixa, wybierz dowolny tytuł i włącz go. Spójrz na prawą krawędź ekranu. Przywołaj pasek kontrolek strzałką w dół i spójrz jeszcze raz”. W `auto`: ja uruchamiam aplikację, a użytkownik prowadzi pilotem po Netflixie, bo wybór tytułu zależy od jego konta. *Elementy:* kafelek Netflix na ekranie głównym; tytuł w rzędzie na stronie głównej Netflixa; pasek kontrolek odtwarzacza. *Co powinno być widać:* przy prawej krawędzi nie ma paska przewijania, także przy pokazanym pasku kontrolek; po wyjściu z odtwarzania (Back) strona główna, okno tytułu i wyszukiwanie wyglądają jak zawsze i ramka D-pada chodzi po nich. *Pytanie końcowe:* „Czy podczas odtwarzania widziałeś jakikolwiek pasek przewijania?” Wiersze: S1–S5.
2. **Kalibracja zapisuje przycisk pilota** (S6–S11). *Co to daje:* nowy przycisk pilota ustawia się jednym poleceniem, bez edycji pliku. *Zaproszenie:* „Naciśnij przycisk asystenta na pilocie, gdy powiem. Potem naciśnij go jeszcze raz w działającej aplikacji. Potem nic nie naciskaj przez minutę. Na końcu naciśnij dwa dowolne przyciski”. *Co powinno być widać:* zapis przycisku w `input.json` i w logu, w trybie głównym ten przycisk daje akcję Klawiatura z pilota, po minucie ciszy plik bez zmian i kod 17, a kalibracja bez flagi nic nie zapisuje. Wszystkie naciśnięcia zostają przy użytkowniku, bo sprawdzamy jego pilota (urządzenie, nie funkcję). Wiersze: S6–S11.
3. **Zgubiony wynik polecenia okna** (S12). *Co to daje:* gdy odpowiedź okna zginie, aplikacja nie zawiesza ekranu na zawsze (DW-49). *Zaproszenie:* brak, to dowód do przeczytania. Użytkownik może pominąć tę część. *Co powinno być widać:* testy przechodzą. Wiersz: S12.
4. **Skrypty kontroli z jedną funkcją** (S13–S16). *Co to daje:* narzędzia kontroli mają jedną kopię funkcji, a samotesty i bieg na żywo to potwierdzają. *Zaproszenie:* brak, to wynik poleceń. W S15 ekran miga, a użytkownik nie używa klawiatury ani myszy. *Co powinno być widać:* samotesty zielone, bieg na żywo zielony, jedyny znany czerwony wiersz to `fetch-interceptor-live`. Wiersze: S13–S16.

## Źródła

- Pliki ticketów w `_bmad-output/backlog/` i ich plany `-plan.md` (`## Verification` zastępuje Behavior verification; kryteria akceptacji ticketu zastępują Done when): `bug-w-netflixie-podczas-odtwarzania-widac-scrollbar-przegladarki` (id 25, merge `c8003c5`), `story-kalibracja-zapisuje-wybrany-przycisk-klawiatura-do-input-json` (id 4, MED-8, merge `1a8231b`), `bug-window-command-result-loss-unblocks-evaluation` (id 15, MED-9, merge `dc7af5e`), `story-wspolny-modul-skryptow-smoke-browserhost` (id 21, MED-10, merge `17a644f`).
- Brief `acceptance-backlog.md` Backlog Leada (lista dostarczonych ticketów, decyzje `(auto)`, zakres). `phase.py --scope backlog` nie widzi dostarczonych ticketów (tematy merge nie mają postaci `ticket/backlog-<id>-`), więc lista idzie z briefu.
- Kod: `src/MediaStation.Core/Input/KeyboardPick.cs` (wpisy `calibrationPickStart`, `calibrationPickSaved`, `calibrationPickFailed`), `src/MediaStation.Core/Cli/ExitCode.cs` (17 `CalibrationNoPress`, 18 `CalibrationSaveFailed`), `web/page/drivers/netflix/watch-scrollbar.ts`, `tools/MediaStation.Checks.psm1`.
- Skrypty: `tools/check-checks-module.ps1`, `tools/check-browserhost-e2e.ps1` (z `-SelfTest`).
- Wzór: `epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`.
- Wpisy logu: `A inventory --version-contains 82da475 LOGS` nie ma przebiegu builda `82da475` (`runs: 0`). Na ALDER najnowszy build w logach to `e01f8fd` (24.10.2026), bez wpisów `pageScreen`, `action` i `rawInput`. Dlatego asercje wzięto z kodu (`BrowserHost.PageMessages.cs`, `LogActionSink.cs`, `LogRawInputSink.cs`, `KeyboardPick.cs`) i są **niezweryfikowane na żywym logu** (patrz Uwagi). Wpisy `start` (`data.version`) i `snapshotPublished` są w logach `e01f8fd`.

**Poza zakresem odbioru (pokrywają testy z planów ticketów):** parser CLI i złe kombinacje argumentów (kod 2), `KeyboardButtonMapping.Apply`, zapis atomowy z kopią `.bak` i odmowa zapisu (kod 18), deduplikacja usages (DW-24, kryterium 6 ticketu id 4), 15 testów reguły arkusza w jsdom, logika odzyskania po utracie wyniku okna (testy DW-49). Odbiór pokazuje to, czego te testy nie widzą: prawdziwy pilot, prawdziwy Edge z Netflixem, prawdziwy plik w `%LOCALAPPDATA%` i prawdziwy bieg narzędzi.

## Przygotowanie (P0)

Legenda: `A` = `uv run .claude/skills/fp-acceptance/scripts/acceptance.py`, `LOGS` = `--logs "%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl"`, `PS` = `powershell -NoProfile -ExecutionPolicy Bypass -File`, `FORBID` = `--forbid-level warn,error --allow "msg=appIconMissing"`, `EXE` = `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`, `PLAN` = `_bmad-output/backlog/backlog-2026-12-01-acceptance.md`, `CFG` = `%LOCALAPPDATA%\MediaStation\config`, `HEADSHA` = skrócony HEAD z P0.1.

| # | Krok | Oczekiwane |
|---|------|------------|
| P0.1 | Polecenie identyfikacji z `AGENTS.md`; `git rev-parse --short HEAD`; `git status --porcelain -- src web tools` | UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`); drzewo bez zmian w `src`, `web`, `tools`; HEAD zapisany jako `HEADSHA` (jeśli różni się od `82da475`, `git diff --stat 82da475 HEAD -- src web tools` zapisany w dowodzie) |
| P0.2 | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | exit 0; `EXE` świeży (data pliku po poleceniu) |
| P0.3 | Żaden proces `MediaStation.exe` nie działa; żaden `msedge.exe` z `profiles\netflix` w linii poleceń; kafelek `netflix` w `CFG\apps.json` ma `cdpPort` (zapisz wartość; domyślnie 9224) i port jest wolny (`Get-NetTCPConnection -LocalPort <port>`); port 9237 wolny; brak zaplanowanego `MediaStation-PauseMeasure`; plik `foreground.lock` nie blokuje (reguła z `AGENTS.md`) | wszystko czyste; wartości w dowodzie |
| P0.4 | Kopie: `CFG\input.json` do `%TEMP%\mediastation-briefs\acceptance-backlog\input.orig.json` i `CFG\apps.json` do `apps.orig.json`; `Get-FileHash` obu (SHA256 w dowodzie) | kopie istnieją; hasze zapisane; `CFG\input.json` ma urządzenie `VID_1915&PID_1025` z `source: remote` |
| P0.5 | Przygotowanie `input.json` do S6: z urządzenia `remote` w `CFG\input.json` usunąć wpis `"keyboard"` z `keys` i z `hid` (zostaje reszta, w tym `home`, `ok`, `up`); `Get-FileHash` po zmianie zapisać jako `H0`; sprawdzić, że w pliku nie ma słowa `keyboard` przy urządzeniu `remote` | plik poprawny (`ConvertFrom-Json` bez błędu); brak mapowania Klawiatura dla `remote`; `H0` w dowodzie. Powód: bez tego zapis z S6 nie byłby widoczny, bo przykładowy config już mapuje przycisk asystenta |
| P0.6 | Pilot G20S Pro z donglem USB podłączony; użytkownik wskazuje przycisk asystenta (mikrofon) | przycisk wskazany i zapisany w dowodzie; jeśli pilot nie ma tego przycisku, użytkownik wybiera inny przycisk i S6–S8 używają go (adaptuj `data.key` w S6 i S8) |
| P0.7 | Konto Netflix i zgody: użytkownik zaloguje profil w oknie Netflixa albo potwierdza, że jest zalogowany; zgadza się na ok. 2 minuty odtwarzania dowolnego tytułu na prawdziwym koncie (S2); zgadza się na bieg S15 (ekran miga, ok. kilku minut bez klawiatury i myszy) | zgody w dowodzie; jeśli użytkownik odmawia S2, S2–S4 `not-applicable` z powodem „brak zgody na odtwarzanie” |
| P0.8 | Głos i nakładka: `A say "test głosu" --voice "pl-PL"`; `A overlay start --lang pl` | głos mówi po polsku; nakładka startuje (pierwszy start kompiluje ją) |

## Scenariusze

Wspólne: okno logu wiersza zaczyna się od `A mark` tuż przed czynnością (`<mark>`), chyba że wiersz wskazuje inaczej. Wiersze `user-hardware` używają `A wait --since <mark> --for "<SPEC>" --say "<zaproszenie>" --voice "pl-PL" --timeout 60 LOGS` (S6 i S10 mają `--timeout 90`), a potem `A check --since <mark> ... LOGS`. Wiersz `observation` zapisuje słowa użytkownika.

| # | Scenariusz | Aktor | Oczekiwane | Asercja | Rodzaj | Done when |
|---|------------|-------|------------|---------|--------|-----------|
| S1 | Uruchomienie świeżego builda: `A launch --exe EXE --ready "msg=snapshotPublished" LOGS`, potem `A focus --pid <pid>` (aplikacja uruchomiona z terminala nie bierze pierwszego planu sama) | agent | aplikacja działa, build to `HEADSHA`, ekran główny na wierzchu | `A check --since <mark> --expect "msg=start,data.version~=HEADSHA:1" --expect "msg=snapshotPublished" FORBID LOGS` | pass/fail | id 25 K1 (warunek wstępny) |
| S2 | Na pilocie: wejść w kafelek Netflix OK, wybrać tytuł, włączyć odtwarzanie; spojrzeć na prawą krawędź ekranu; strzałką w dół przywołać pasek kontrolek i spojrzeć jeszcze raz | observation | przy prawej krawędzi nie ma paska przewijania, ani bez, ani z paskiem kontrolek; pasek kontrolek, panele i ramka D-pada działają jak dawniej | brak skryptu; sędzią jest użytkownik: zapisz jego słowa (np. „brak paska”, albo „jest pasek, szerokość ok. …”) i czy pasek kontrolek reagował na strzałki | observation | id 25 K1 |
| S3 | Log potwierdza, że użytkownik był na ekranie odtwarzania (inaczej S2 nic nie dowodzi) | agent | wpis `pageScreen` z `name=watch` w oknie od S1 | `A check --since "row:S1" --plan PLAN --expect "msg=pageScreen,data.name=watch" FORBID LOGS`. Wpis niezweryfikowany na żywym logu (Uwagi) | pass/fail | id 25 K1 (dowód obecności) |
| S4 | Po odtwarzaniu Back (wyjście na stronę główną Netflixa); otworzyć okno tytułu OK; wejść w wyszukiwanie w nagłówku; ramka D-pada chodzi po rzędach | observation | strona główna, okno tytułu i wyszukiwanie wyglądają jak dawniej; nic nie zniknęło ani nie przeskoczyło po wyjściu z odtwarzania; ramka D-pada widoczna i reaguje | brak skryptu; sędzią jest użytkownik: zapisz jego słowa | observation | id 25 K1 (And), K3 |
| S5 | Zamknięcie aplikacji: `A close --pid <pid>`; potem sprawdzenie, że nie działa `MediaStation.exe` ani `msedge.exe` z `profiles\netflix` | agent | aplikacja zamknięta; brak procesów; w logu segmentu 1 nie ma `warn` ani `error` | `A check --since "row:S1" --plan PLAN FORBID --expect "msg=start:1" LOGS`; polecenie procesów (Get-CimInstance Win32_Process) zwraca puste | pass/fail | id 25 K1, K3 |
| S6 | Kalibracja z wyborem przycisku: agent uruchamia `EXE --calibrate-input --pick-keyboard` (`Start-Process -PassThru`, `$p` zapamiętany), użytkownik naciska przycisk asystenta | user-hardware | w ciągu 60 s przycisk zostaje zapisany; log ma wpis startu i wpis zapisu | `A wait --since <mark> --for "msg=calibrationPickSaved,src=input" --say "Naciśnij przycisk asystenta na pilocie" --voice "pl-PL" --timeout 90 LOGS` (przycisk: asystent; wpis niezweryfikowany na żywym logu) | pass/fail | id 4 K2, K5 |
| S7 | Skutek S6 w pliku i kod wyjścia: `$p.WaitForExit(); $p.ExitCode`; odczyt `CFG\input.json`, `CFG\input.json.bak`, sprawdzenie braku `CFG\input.json.tmp` | agent | kod 0; w `remote` jest `"keyboard"` dla przycisku (w `hid`: `"0x000C:0x00CF"`, albo w `keys` pod jego VK); `input.json.bak` ma haszem `H0` (poprzednia wersja); brak `.tmp`; plik poprawny; reszta pliku bez zmian | `A check --since <S6 mark> --expect "msg=calibrationPickStart:1" --expect "msg=calibrationPickSaved:1" --ordered FORBID LOGS`; `$p.ExitCode` = 0; `Get-FileHash input.json.bak` = `H0`; `ConvertFrom-Json` bez błędu. Zapisz `data.section` i `data.key` z wpisu zapisu (pomiar; ticket oczekuje `hid` i `0x000C:0x00CF` dla przycisku asystenta); zapisz `H1` = hasz `input.json` po zapisie | pass/fail with measurement | id 4 K2, K3, K5 |
| S8 | Zapisany przycisk działa: agent uruchamia aplikację (`A launch --exe EXE --ready "msg=snapshotPublished" LOGS`, `A focus --pid`), użytkownik naciska ten sam przycisk na ekranie głównym; agent potem zamyka aplikację (`A close`) | user-hardware | log ma akcję Klawiatura z pilota | `A wait --since <mark> --for "msg=action,src=input,data.kind=keyboard,data.source=remote" --say "Naciśnij ten sam przycisk" --voice "pl-PL" --timeout 60 LOGS`, potem `A check ... FORBID LOGS` (wpis niezweryfikowany; ticket 4 zapowiada `action {kind: keyboard, source: remote}`) | pass/fail | id 4 K2 (Verify, krok z pilotem) |
| S9 | Brak naciśnięcia: agent uruchamia `EXE --calibrate-input --pick-keyboard`; użytkownik nic nie naciska przez 60 s (agent mówi to na początku) | agent | po ok. 60 s proces kończy się kodem 17; plik bez zmian; w logu jeden wpis porażki | `$p.WaitForExit(75000)`; `$p.ExitCode` = 17; `Get-FileHash input.json` = `H1`; `A check --since <mark> --expect "msg=calibrationPickFailed,level=warn,src=input:1" --allow "msg=calibrationPickFailed" --forbid-level warn,error LOGS` | pass/fail | id 4 K4, K5 |
| S10 | Kalibracja bez flagi: agent uruchamia `EXE --calibrate-input`; użytkownik naciska 2–3 dowolne przyciski pilota w ciągu 60 s; proces sam się kończy | user-hardware | log zbiera surowe wejście (jak dawniej); proces kończy się kodem 0 po 60 s; plik bez zmian | `A wait --since <mark> --for "msg=rawInput,src=input:>=2" --say "Naciśnij kilka przycisków" --voice "pl-PL" --timeout 90 LOGS`; potem `$p.WaitForExit(75000)`, `$p.ExitCode` = 0, `Get-FileHash input.json` = `H1`, brak `calibrationPickSaved` w oknie (`--expect "msg=calibrationPickSaved:0"`). `rawInput` niezweryfikowany na żywym logu | pass/fail | id 4 K1 (bez flagi), Boundaries |
| S11 | Przywrócenie konfiguracji: `CFG\input.json` z `input.orig.json`; usunięcie `input.json.bak`, jeśli powstał; hasz `input.json` równy hasłowi z P0.4 | agent | `input.json` taki jak przed odbiorem | `Get-FileHash CFG\input.json` = SHA256 z P0.4; brak `input.json.bak` i `.tmp` | pass/fail | porządek po S6–S10 |
| S12 | Dowód DW-49: `dotnet test MediaStation.slnx --filter "Category!=Desktop&(FullyQualifiedName~OrchestratorForegroundTests\|FullyQualifiedName~OrchestratorLoopTests)"` (raz) | agent | testy przechodzą; liczba testów zapisana (ticket zapisał 38 w `OrchestratorForegroundTests` i 1 w `OrchestratorLoopTests`) | exit 0, 0 czerwonych, 0 pominiętych; zapisz liczbę testów (pomiar); log polecenia do `%TEMP%\mediastation-briefs\acceptance-backlog\s12-test.log` | pass/fail with measurement | id 15 (kryterium 5) |
| S13 | Samotest modułu: `PS tools/check-checks-module.ps1` (Windows PowerShell 5.1) i, jeśli jest `pwsh`, `pwsh -NoProfile -File tools/check-checks-module.ps1` | agent | wiersze `import`, `browserhost-copies`, `browserhost-copies-rule`, `browserhost-profile-calls`, `get-profile-processes`, `missing-module` mają PASS. Znany czerwony wiersz `fetch-interceptor-live` (id 21; czerwony też na bazie `7a145fb` na ALDER) jest wyłączony z werdyktu | każdy bieg: lista PASS/FAIL w dowodzie; jedyny dozwolony FAIL to `fetch-interceptor-live`. Jeśli na UM760 jest zielony, zapisz to (pomiar); kod wyjścia 0 albo 1 z tym jednym FAIL | pass/fail with measurement | id 21 K1, K3 |
| S14 | Samotest e2e: `PS tools/check-browserhost-e2e.ps1 -SelfTest` (z korzenia repo, 5.1 i `pwsh`, jeśli jest) | agent | exit 0; wyjście zawiera `each of 25 mutations fails exactly its own row` | kod wyjścia i ta fraza w wyjściu | pass/fail | id 21 K2 |
| S15 | Bieg na żywo, jedyny dowód, że wspólna funkcja działa w prawdziwym biegu: `PS tools/check-browserhost-e2e.ps1` (bez `-SelfTest`, z `-Publish` tylko gdy S2/P0.2 nie zbudował `EXE`); użytkownik nie rusza klawiatury ani myszy | agent | exit 0; raport z werdyktem na wymaganie; po biegu brak procesów profilu `browserhost-check` | kod wyjścia; raport skryptu zapisany do dowodu; `Get-CimInstance Win32_Process` bez `profiles\browserhost-check`; zapisz czas biegu (pomiar). Jeśli skrypt pada z powodu spoza `Get-ProfileProcesses` (sieć, port, strona przykładowa), zapisz przyczynę z raportu: to obserwacja, nie decyzja agenta | pass/fail with measurement | id 21 (wymaganie 2, bieg na żywo) |
| S16 | Zamknięcie odbioru: brak procesów `MediaStation.exe` i `msedge.exe` z `profiles\netflix`; `CFG\apps.json` taki jak w P0.4; `git status --porcelain -- src web tools` bez zmian | agent | nic nie zostało po odbiorze | polecenie procesów puste; `Get-FileHash CFG\apps.json` = hasz z P0.4; `git status` jak w P0.1 | pass/fail | porządek |

Dlaczego każdy scenariusz:

- **S1.** Bez świeżego builda i zalogowanej aplikacji reszta części 1 nie ma sensu. Jeśli zawiedzie, stary build maskuje wynik.
- **S2.** To jedyny dowód, że poprawka działa w prawdziwym Edge, bo testy używają atrap arkuszy. Zawiedzie, gdy pasek Netflixa należy do kontenera `div`. Wtedy bug 25 wraca i potrzebna jest nowa poprawka.
- **S3.** Bez wpisu `pageScreen` `watch` nie wiadomo, czy S2 patrzył na ekran odtwarzania.
- **S4.** Potwierdza, że reguła działa tylko na `/watch` i nie psuje innych ekranów. Zawiedzie, gdy arkusz zostaje włączony po wyjściu z odtwarzania.
- **S5.** Zamyka część 1 i zbiera ostrzeżenia z całego biegu.
- **S6.** Pierwszy raz zapis z kalibracji działa z prawdziwym pilotem. Bez niego rodzina nadal edytuje plik ręcznie.
- **S7.** Sprawdza skutek zapisu: plik, kopia, kod 0. Zawiedzie, gdy zapis zniszczy `input.json`.
- **S8.** Dowodzi, że zapisany przycisk coś robi w aplikacji. Bez tego zapis mógłby trafić do złej sekcji.
- **S9.** Sprawdza zachowanie przy braku naciśnięcia: plik nietknięty i kod 17.
- **S10.** Pilnuje, że kalibracja bez flagi działa jak dawniej (zakaz zmiany z ticketu).
- **S11.** Przywraca konfigurację użytkownika, żeby odbiór niczego nie zostawił.
- **S12.** Daje dowód dla ticketu bez kodu; bez niego DW-49 opiera się tylko na wpisie w Notes.
- **S13, S14.** Pilnują, że jedna definicja i brak kopii w ośmiu skryptach trzymają się w obu edycjach PowerShella.
- **S15.** Jedyny dowód, że skrypty BrowserHost z jedną funkcją działają w prawdziwym biegu. Zawiedzie, gdy brakuje parametru `-ProfileDir` w którymś wywołaniu, czego samotesty mogły nie złapać.
- **S16.** Pilnuje czystego końca.

## Uwagi

- **Wpisy logu niezweryfikowane.** Brak przebiegu builda `82da475` w logach. Nazwy i pola wzięto z kodu: `calibrationPickStart {waitSeconds}`, `calibrationPickSaved {signature, section, key}`, `calibrationPickFailed {reason}` (`KeyboardPick.cs`, źródło `input`); `action {kind, phase, source}` (`LogActionSink.cs`); `rawInput` (`LogRawInputSink.cs`); `pageScreen {appId, name, root}` z `name` w camelCase (`BrowserHost.PageMessages.cs`). Przy pierwszym biegu na UM760 sesja odbioru robi `A inventory --version-contains HEADSHA LOGS` i poprawia SPEC, który się nie zgadza, zanim wypełni wiersz.
- **Wiersze `user-hardware` dla pilota.** S6, S8 i S10 zostają przy użytkowniku także w `auto`. Klawisze z `press` to klawiatura bez urządzenia, więc nie dowodzą pilota. Wszystko, co pokazuje agent wstrzykniętym wejściem, to nic: ten plan nie ma wierszy `agent-input`, bo odbiór części 1 prowadzi użytkownik sam (jego konto Netflix, jego wybór tytułu).
- **Przycisk z VK.** Jeśli przycisk, który użytkownik naciśnie w S6, dochodzi z kodem VK, zapis idzie do `keys` zamiast do `hid`. To nie błąd. S7 zapisuje sekcję i klucz jako pomiar, a w S8 działa ten sam przycisk.
- **Odmowa zapisu (kod 18).** Wiersz o kodzie 18 nie jest w planie: wymaga uszkodzonego `input.json`, a pokrywają go testy (`KeyboardPickTests`, `InputConfigFileTests`). Nie psujemy pliku użytkownika.
- **Rozmiar okna w S2.** Kryterium ticketu wspomina zmianę rozmiaru okna. Pod telewizorem okno jest pełnoekranowe, więc tego nie próbujemy. Reguła jest statyczna, a testy ćwiczą synchronizację w każdym ticku.
- **Foreground.** Tylko jedna sesja prowadzi żywą maszynę. Użytkownik nie używa myszy ani klawiatury podczas S15 (skrypt bierze pierwszy plan). Blokadę `foreground.lock` sprawdza P0.3.
- **`dotnet test` w S12.** Jeśli Application Control blokuje świeży host testów na UM760, S12 jest `not-applicable` z tym powodem, a dowód ticketu 15 zostaje tym z jego Notes (fallback z `fp-acceptance`, DW-28).

## Kryterium odbioru

- **Muszą przejść:** S1, S3, S5–S7, S9–S11, S13–S14, S16 (pass/fail). S12 przechodzi (pomiar: liczba testów).
- **Mogą się różnić z wyjaśnieniem:** S13 (jedyny dozwolony czerwony wiersz to `fetch-interceptor-live`); S8 i S10, gdy różnica wynika z wpisu logu, którego brakuje w buildzie (SPEC do poprawienia, nie porażka produktu; sesja odbioru zapisuje to w dowodzie); S15, gdy przyczyną jest sieć, port albo strona przykładowa, a nie `Get-ProfileProcesses`.
- **Obserwacje (werdykt użytkownika):** S2 i S4. S2 „jest pasek” to porażka ticketu 25: wraca do Sofii jako nowe zadanie (hipoteza: pasek należy do kontenera `div`, nie do dokumentu).
- **Zaakceptowane** znaczy dla projektu: cztery zadania z backlogu są przyjęte na UM760 (lub wskazane punkty wróciły do Sofii jako nowe zadania), a reguła paska tylko na `/watch`, kody 17 i 18 i jedna definicja `Get-ProfileProcesses` są stałymi elementami produktu. Odbiór niczego nie zamyka: kończy go `verdict` w tym planie.

## Wyniki

| # | Wynik | Dowód |
|---|-------|-------|
| P0 | | |
| S1 | | |
| S2 | | |
| S3 | | |
| S4 | | |
| S5 | | |
| S6 | | |
| S7 | | |
| S8 | | |
| S9 | | |
| S10 | | |
| S11 | | |
| S12 | | |
| S13 | | |
| S14 | | |
| S15 | | |
| S16 | | |
