---
epic: epic-daily-use
type: acceptance-plan
machine: UM760
base_head: 2bea4113
created: 2026-11-29
status: executed
mode: quick
verdict: accepted
---

# Odbiór epic-daily-use na UM760: plan

Odbiór epiki 14 inicjatywy `initiative-mediastation-mvp`: „Codzienne użycie pod telewizorem”. Wszystkie 15 wpisów (14.1–14.15) ma status `done`. Retro daje werdykt maszyny `accepted-with-open-items`. To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

Plan przygotowano 2026-11-29 w trybie PREPARE, bez nadzoru. Nic nie biegło na żywo: bez aplikacji, bez Edge, bez konta Netflix, bez kontroli `tools/check-*`. Maszyna przygotowania: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, czyli UM760. `base_head` to `2bea4113`. Kod epiki kończy się na `7afaaeec` (scalenie 14.14). Po nim są tylko dokumenty i tickety (`git diff --stat 7afaaeec HEAD -- src tests web tools` jest pusty).

## Warunek wstępny: wersja z kodem epiki

Na UM760 jest zainstalowana MediaStation 0.1.0 (tag `v0.1.0`, commit `143bef1c`, 2026-11-29) w `%LOCALAPPDATA%\Programs\MediaStation\0.1.0`. Zadanie `MediaStation` startuje ją przy logowaniu z `--supervise`. Wersja 0.1.0 powstała przed epiką (`143bef1c` jest przodkiem bazy epiki `34eeec28`). Kod epiki 14 jest tylko na `master`. Dlatego odbiór zaczyna się od wersji z kodem epiki. Są dwie drogi. Wybiera użytkownik (P0.3).

**Droga A, wydanie (zalecana).** Użytkownik publikuje wydania przez workflow wydania (`docs/release.md`). Wbudowana aktualizacja instaluje je przyciskiem. Ta droga sprawdza też aktualizację z 0.1.0 na nową wersję.
1. Push `master` na `origin`. Dziś `origin/master` stoi na `34eeec28`, a `master` ma 116 commitów więcej. Tag musi wskazywać commit, który ma `7afaaeec` (`git merge-base --is-ancestor 7afaaeec v0.1.1`).
2. Tag `v0.1.1` na HEAD `master`. Bez sufiksu, bo prerelease nie dostaje oferty (`releases/latest` go pomija).
3. Przycisk aktualizacji 0.1.0 → 0.1.1 (U1). Ta aktualizacja idzie jeszcze **starą** drogą handoffu, bo handoff robi supervisor starej wersji, a 0.1.0 nie ma kodu 14.2 (retro, „Action items (2)”, warunek wstępny; AD-17, ryzyko przyjęte).
4. Dopiero po U1 i U3: tag `v0.1.2`. Może wskazywać ten sam commit co `v0.1.1` albo późniejszy commit z tym samym kodem. Nie publikuj `v0.1.2` przed U1: wtedy 0.1.0 dostałaby od razu ofertę 0.1.2 i odbiór zgubiłby drugi krok.
5. Przycisk aktualizacji 0.1.1 → 0.1.2 (U6). To jest pełny test handoffu 14.2 (DW-356, DW-357, DW-392): stara wersja ma już kod 14.2, a jej supervisor biegnie z zadania, w prawdziwym jobie instancji zadania.

**Droga B, build `master` bez tagu.** Agent buduje paczki lokalnie (`tools/package.ps1`) i instaluje pierwszą przez `tools/install.ps1`. Drugą wersję stosuje ręcznie przez `--apply-version` (U7). Ta droga sprawdza handoff 14.2 w prawdziwym jobie zadania. Nie sprawdza aktualizacji z 0.1.0 ani przycisku aktualizacji (U1, U3, U6, U12 są wtedy `not-applicable: droga B`), bo zainstalowana wersja nie widzi na GitHubie nowszego wydania.

Pełny test handoffu (DW-392, 14.2) potrzebuje dwóch wersji, z których **stara** ma już kod 14.2. Dlatego droga A potrzebuje dwóch tagów: `v0.1.1`, potem `v0.1.2`. Agent nie robi push ani tagu. Push i tag to decyzja użytkownika (tag publikuje GitHub Release).

## Co odbieramy

- **Aktualizacja bez ryzyka.** Nowa wersja z przycisku startuje, a po niej zawsze żyje supervisor. Gdy nowa wersja padnie zaraz po starcie, MediaStation wraca do poprzedniej wersji. Netflix i Moonlight w tle przeżywają przełączenie wersji. Wcześniej nowy supervisor mógł zginąć razem z zadaniem Windows i zostawić Elizę przed pulpitem.
- **Restart Windows w złym momencie.** Restart albo wylogowanie, gdy nowa wersja jeszcze się sprawdza (okres próbny), nie gubi drogi powrotu i nie liczy się jako nieudany start.
- **Zły config nie blokuje wersji na zawsze.** Błąd w plikach konfiguracji w okresie próbnym cofa wersję, ale po poprawie configu ta wersja może wrócić. Także wtedy, gdy plik przyszedł z innego komputera albo z pendrive'a.
- **Przycisk aktualizacji działa za pierwszym OK.** Także wtedy, gdy w tej samej chwili biegnie dobowe sprawdzenie aktualizacji.
- **Home z pilota zawsze wraca na ekran główny.** Także przy zawieszonym shellu, po wybudzeniu z obcym oknem Edge na wierzchu i po tym, jak Windows zdjął hook klawiatury.
- **Okno bez paska zadań.** Ponowne wejście do Netflixa nie odsłania paska zadań. Po wyłączeniu i włączeniu TV albo po zmianie rozdzielczości ekran główny, kiosk i klawiatura ekranowa są na swoich miejscach.
- **Dźwięk po awarii.** Po awarii MediaStation żadna aplikacja nie zostaje wyciszona na stałe.
- **Kropka zakładki.** Kropka uruchomionej aplikacji ma oddech od napisu i od krawędzi pigułki.
- **Dlaczego teraz.** Wszystkie inne epiki MVP są zamknięte. Ta epika usuwa ostatnie blokady codziennego użycia pod TV bez pomocy autora (Outcome epiki: 7 kolejnych seansów, tydzień bez prośby o pomoc). Bez odbioru projekt nie ma dowodu z prawdziwym zadaniem Windows, prawdziwym restartem, TV na HDMI i pilotem: kontrole na żywo są wyłączone od 2026-11-29, więc każdy wpis ma tylko testy.
- **Poza zakresem.** Moment zastosowania pobranej wersji w trakcie seansu (DW-383, decyzja UX i architektury). Profile Netflixa i PIN (DW-87, DW-88). Testy headless, ustawienia Moonlighta, HBO i Disney+, MCP. Plik configu nadpisany w miejscu plikiem ze starszą datą zapisu (DW-399).
- **Co znaczy „accepted”.** Projekt przyjmuje te poprawki jako stan MVP pod TV. Sofia zamyka epikę. DW-40 i DW-392 dostają `done` albo nowego właściciela według wyniku. Wynik pomiaru A2 decyduje o wpisie naprawczym DW-396 (RM3).

## Pokaz

Segmenty w kolejności przebiegu. Tryb `auto`: agent mówi i robi kroki obsługi (instalacja, paczki, zabicie procesu, pliki), a przyciskiem produktu steruje tylko tam, gdzie urządzenie nie jest dowodem (K1, U1, U6). Użytkownik naciska pilot, gdy dowodem jest pilot, wybudzenie, TV albo restart Windows. Pytanie na końcu segmentu zadaje agent zwykłym tekstem, w stanie neutralnym.

1. **Bramki w izolacji (G1–G3).** Agent uruchamia kontrole instalacji, aktualizacji i supervisora. Każda ma własny katalog i własne zadanie. Użytkownik nie musi patrzeć. Wynik: kod wyjścia każdej.
2. **Nowa wersja z przycisku i przełączenie przy żywych aplikacjach (U1–U12).** Narracja: „Teraz MediaStation sama przechodzi na nową wersję. Netflix i gra w tle mają to przeżyć.” Agent pokazuje przycisk „Zaktualizuj” i naciska OK. Użytkownik wybiera tytuł w Netflixie i włącza grę w Moonlighcie, potem wylogowuje się i loguje (U4). Pytanie: „Czy po przełączeniu wersji Netflix stał w tym samym miejscu, a gra była tą samą sesją?”.
3. **Kropka zakładki (D1).** Narracja: „Zakładka uruchomionej aplikacji ma kropkę.” Pytanie: „Czy kropka ma oddech od napisu i od prawej krawędzi i stoi na środku w pionie?”.
4. **Ponowne wejście do Netflixa (K1–K2).** Agent trzy razy wchodzi do Netflixa z kafelka i wraca Home. Pytanie: „Czy pasek zadań był choć raz widoczny?”.
5. **Home zawsze działa (H1–H4).** Kontrola Home S10 prowadzi użytkownika sama. Potem przerwa bez klawisza i Home z pilota. Potem pilot w strumieniu Moonlight. Pytanie: „Czy Home i strzałki działały od razu po przerwie i w grze?”.
6. **Wybudzenie (W1–W2).** Użytkownik usypia UM760 i budzi go pilotem, trzy razy z ekranem głównym i raz z Netflixem. Pytanie: „Czy po każdym wybudzeniu ekran główny był na wierzchu, bez okna Edge „Nowa karta”?”.
7. **TV off/on i rozdzielczość (T1–T4).** Klawiatura ekranowa otwarta nad wyszukiwaniem Netflixa. Użytkownik wyłącza i włącza TV, potem zmienia rozdzielczość. Pytanie: „Czy klawiatura jest cała na ekranie, a ekran główny i Netflix zakrywają cały ekran?”.
8. **Dźwięk po awarii (A1–A2).** Agent zabija proces MediaStation przy Netflixie i grze w tle. Pytanie: „Czy po powrocie słychać Netflixa i grę, gdy są na pierwszym planie?”.
9. **Zły config w okresie próbnym (C1–C3).** Agent psuje config, stosuje nową wersję, potem kopiuje dobry plik ze starszą datą zapisu. Użytkownik tylko patrzy na ekran błędu configu i na powrót ekranu głównego.
10. **Restart i wylogowanie w okresie próbnym (R1–R6).** Agent stosuje celowo zepsutą wersję. Użytkownik restartuje Windows, potem wylogowuje się, gdy zepsuta wersja próbuje startować. Na końcu MediaStation sama wraca do dobrej wersji. Pytanie: „Czy ekran główny dobrej wersji wrócił bez twojego dotyku?”.
11. **Sprzątanie (Z1).**

## Źródła

- Plik epiki: `epic-daily-use/epic-daily-use.md` (Done when 1–8, Boundaries, „Must not change”, Notes z decyzjami `(auto)`).
- Retro: `epic-daily-use/epic-daily-use-retrospective.md`, „Action items (2)”, punkty 1–11, oraz „Werdykt odbioru” (czerwony punkt 1–3 albo zgubiony Edge lub Moonlight przy handoffie daje `rejected`).
- Handoff Epic leada: `%TEMP%\mediastation-briefs\epic-daily-use-handoff.md` (merge SHA, decyzje `(auto)`, nowe wpisy DW).
- Plany wpisów: `epic-daily-use/tickets/*-plan.md`, sekcje Design Notes (decyzje `(auto)`, w tym 14.3 D6, 14.6, 14.7, 14.10, 14.11, 14.15).
- Architektura: `architecture-mediastation/architecture-mediastation.md`, AD-17 („Plik próby”, „Kody wyjścia i błąd configu w okresie próbnym”, „Koniec sesji Windows”, „Start i obserwacja nowego supervisora”, „Dowód w odbiorze”), AD-8, AD-10.
- Rejestr `deferred-work.md`: otwarte wpisy z właścicielem tego odbioru: DW-40, DW-392, DW-396. Wpisy z punktem w odbiorze: DW-397 (B11, B13), DW-398 (punkt 8). Wpisy epiki z `status: done`: DW-31, DW-321, DW-328, DW-333, DW-356, DW-357, DW-376, DW-380.
- Kontrole: `tools/check-install.ps1`, `tools/check-update.ps1`, `tools/check-supervise.ps1`, `tools/check-home-s10.ps1`. Epika nie zmieniła `tools/`.
- Wydanie: `docs/release.md` (tag, oferta, „When”: sprawdzenie przy starcie i co 24 h).
- Inwentarz logu: `A inventory --version-contains 2bea4113` nie zna przebiegu na HEAD (`runs: 0`). Najnowszy zalogowany build to `cc7685e9` (przed epiką). Wydana 0.1.0 nie ma jeszcze wpisu `start` w logu. Dlatego każdy wpis logu epiki w asercjach jest wzięty z kodu na `2bea4113` (Uwagi, „Niesprawdzone wpisy”).
- Wzór układu: `tickets/batch-acceptance-epics-10-11-13-um760-acceptance.md`.

## Legenda

- `A` = `uv run .claude/skills/fp-acceptance/scripts/acceptance.py`
- `PS` = `powershell -NoProfile -ExecutionPolicy Bypass -File`
- `LOGS` = `--logs "%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl"`
- `F` = `--forbid-level warn,error`
- `IR` = `%LOCALAPPDATA%\Programs\MediaStation` (katalog instalacji). `DR` = `%LOCALAPPDATA%\MediaStation` (data root).
- `<V1>`: pierwsza wersja z kodem epiki. Droga A: `0.1.1`. Droga B: `0.1.1-acc.1`.
- `<V2>`: druga wersja z kodem epiki. Droga A: `0.1.2`. Droga B: `0.1.1-acc.2`.
- `<VC>` = `0.1.9-config.1`: dobra paczka z HEAD do testu configu. `<VX>` = `0.1.9-broken.1`: paczka z HEAD bez `shell\index.html`. Obie mają sufiks, więc nigdy nie pasują do prawdziwego wydania.
- Wersja paczki nie ma SHA. Wpis `start` wersji z paczki ma `data.version` równe wersji paczki (`package.ps1`, `IncludeSourceRevisionInInformationalVersion=false`). Świeżość buildu sprawdza więc P0.2 (HEAD paczki albo tagu), a nie `~=<HEAD7>`.
- `<moon>` = `moonlight-pc`, `<nf>` = `netflix` (id kafelków z `apps.json`).
- `<dziecko>`: `MediaStation.exe` bez `--supervise` w linii poleceń. `<sup>`: `MediaStation.exe` z `--supervise`.
- Okno asercji: `--since "row:<wiersz>" --plan <ten plan>` albo `A mark` tuż przed krokiem.
- Procesy: `Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe' OR Name='msedge.exe' OR Name='Moonlight.exe'" | Select ProcessId, CommandLine`. Edge Netflixa to `msedge.exe` z `profiles\netflix` w linii poleceń.

## Przygotowanie

| # | Krok | Oczekiwane |
|---|---|---|
| P0.1 | `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | `MEDIASTATION`, `F7BSI`, `EliteMini Series`: UM760. Inna maszyna: stop, pytanie do użytkownika. |
| P0.2 | `git status --porcelain`, `git rev-parse --short HEAD`, `git merge-base --is-ancestor 7afaaeec HEAD`. Droga A dodatkowo: `git merge-base --is-ancestor 7afaaeec v0.1.1` i `gh release view v0.1.1` (zip i `.sha256`). | HEAD ma kod epiki. Zapisany jako `<HEAD7>`. Droga A: tag `v0.1.1` ma `7afaaeec`, wydanie ma oba pliki. |
| P0.3 | Decyzja użytkownika: droga A (push `master`, tag `v0.1.1`, potem po U3 tag `v0.1.2`) albo droga B (paczki lokalne). | Odpowiedź zapisana. Bez decyzji: droga B. |
| P0.4 | `dotnet test --filter "Category!=Desktop"` raz. W `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npx vitest run`. | Kod 0 wszędzie. Znane flaki DW-348 i DW-395: czerwony test z tą nazwą jest zapisany, nie zatrzymuje odbioru. |
| P0.5 | `dotnet restore tests/MediaStation.Core.Tests`, potem `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (dla bramek G). Paczki: `PS tools/package.ps1 -Version 0.1.9-config.1 -OutDir $env:TEMP\acc14` i `-Version 0.1.9-broken.1`. Droga B dodatkowo `-Version 0.1.1-acc.1` i `-Version 0.1.1-acc.2`. | Kod 0. Zipy w `$env:TEMP\acc14`. |
| P0.6 | Samotesty: `PS tools/check-install.ps1 -SelfTest`, `PS tools/check-update.ps1 -SelfTest`, `PS tools/check-supervise.ps1 -SelfTest`, `PS tools/check-home-s10.ps1 -SelfTest`. | Kod 0 każdy. |
| P0.7 | Kopia `DR\config\` do `$env:TEMP\acc14\config-backup` przez `Copy-Item -Recurse` (kopia zachowuje datę zapisu plików). Zapis stanu: `DR\rejected-versions.json`, `DR\probation.json`, `DR\audio-muted.json` (czy istnieją, treść). | Kopia istnieje. C3 i Z1 jej używają. |
| P0.8 | Sprzęt: TV na HDMI (jeśli jest), pilot G20S Pro, klient Moonlight z `moonlightExe` w `settings.json`, host `alder` włączony i sparowany, konto Netflix. | Lista: co jest, czego nie ma. Wiersz bez sprzętu ma wynik `not-applicable` z powodem. |
| P0.9 | `Get-ScheduledTask MediaStation` (akcja, wyzwalacz), `Get-ScheduledTaskInfo MediaStation`, procesy (Legenda). Zadanie `MediaStation-PauseMeasure` niezarejestrowane. | Akcja `IR\0.1.0\MediaStation.exe --supervise`, jeden wyzwalacz „at logon”. Stan procesów zapisany. |
| P0.10 | `A say "Zaczynamy odbiór." --voice "pl-PL"`, `A overlay start --lang pl`. | Głos słychać. Nakładka jest na ekranie. |

## Scenariusze

Kontrole na żywo są wyłączone dla sesji agentów od 2026-11-29 (`live_checks` w `_bmad/custom/fp-lead-core.toml`). Odbiór użytkownika jest poza tym przełącznikiem. Bramki G i kontrolę H1 uruchamia tylko sesja odbioru i tylko po zgodzie użytkownika na start odbioru.

Każdy wiersz z punktem retro ma go w kolumnie Scenariusz jako „(retro N)”.

| # | Scenariusz | Actor | Expected | Assertion | Kind | Done when |
|---|---|---|---|---|---|---|
| G1 | Instalacja w izolacji, kontrola | agent | Paczka, instalacja do katalogu wersji, zadanie testowe, supervisor. | Przed G1: zatrzymaj zainstalowaną MediaStation (`Stop-ScheduledTask MediaStation`, potem zamknij `<sup>` i `<dziecko>`), bo kontrola wymaga braku `MediaStation.exe` spoza swojego katalogu. `PS tools/check-install.ps1`. Pass: `VERDICT PASS`. | pass/fail | E14:7 |
| G2 | Aktualizacja w izolacji, kontrola | agent | Oferta, pobranie, suma, handoff do N+1 na buildzie z HEAD. | `PS tools/check-update.ps1`. Pass: `VERDICT PASS`. | pass/fail | E14:1, 2, 7 |
| G3 | Supervisor w izolacji, kontrola | agent | Restart po awarii, handoff, rollback po 3 nieudanych startach, sprzątanie na buildzie z HEAD. | `PS tools/check-supervise.ps1`. Pass: `VERDICT PASS`. Wpis `warn updateCheckFailed` z HTTP 403 albo 429 jest dozwolony (11.23). Po G3: `Start-ScheduledTask MediaStation` (0.1.0 wraca z zadania). | pass/fail | E14:1, 7 |
| U1 | Przycisk aktualizacji 0.1.0 → 0.1.1 (droga A) | agent-input | Na ekranie głównym 0.1.0 jest przycisk „Zaktualizuj”. Jedno OK: „Pobieram aktualizację…”, potem ekran główny 0.1.1. Droga B: `not-applicable: droga B`. | Warunek: `A check --since <mark startu 0.1.0> LOGS --expect "msg=updateAvailable,data.version=0.1.1:>=1"`. `A focus --pid <dziecko>`, `press up ok`. Potem `A wait --since <mark> LOGS --timeout 900 --for "msg=updateDownload" --for "msg=updateStaged" --for "msg=applyUpdate"`, potem `A check --since <mark> LOGS --expect "msg=superviseHandoff:1" --expect "msg=start,data.version~=0.1.1:>=1"`. | pass/fail | E14:2 |
| U2 | Instalacja `<V1>` skryptem (droga B) | agent | `<V1>` w `IR\0.1.1-acc.1`, zadanie wskazuje `<V1>` z `--supervise`. Droga A: `not-applicable: droga A`. | Przed: `Stop-ScheduledTask MediaStation`. `PS tools/install.ps1 -Package $env:TEMP\acc14\MediaStation-0.1.1-acc.1-win-x64.zip`. Potem `Get-ScheduledTask MediaStation`: jeden wyzwalacz „at logon”, akcja `IR\0.1.1-acc.1\MediaStation.exe --supervise`. | pass/fail | E14:7 |
| U3 | Stan po pierwszej aktualizacji starą drogą (droga A) | agent | Zapis, czy supervisor 0.1.1 żyje 5 min po U1. Stara droga (kod 0.1.0) może zgubić nowego supervisora razem z zadaniem (DW-356, ryzyko przyjęte w AD-17). Droga B: `not-applicable: droga B`. | Po 5 min: procesy (Legenda): czy jest `<sup>` z `IR\0.1.1\`; `Get-ScheduledTask MediaStation` akcja wskazuje `0.1.1`; `Get-ScheduledTaskInfo MediaStation` `LastTaskResult`. Zapis wyniku. Brak supervisora nie jest porażką: U4 i tak startuje `<V1>` z zadania. Po U3 użytkownik publikuje `v0.1.2`. | pomiar | E14:1 |
| U4 | `<V1>` startuje z zadania po logowaniu | user-hardware | Użytkownik wylogowuje się i loguje. Ekran główny `<V1>` bez dotyku. Supervisor `<V1>` biegnie z zadania, więc w prawdziwym jobie instancji zadania. | `A wait --since <mark przed wylogowaniem> LOGS --timeout 600 --for "msg=start,data.version~=<V1>" --for "msg=superviseShutdownOrder,data.level=1023" --for "msg=superviseChildStarted" --for "msg=readySignaled"`. `data.args` wpisu `start` supervisora zawiera `--supervise`. Hint: „Wyloguj się i zaloguj”. | pass/fail | E14:1 (14.14) |
| U5 | Netflix i gra w tle przed przełączeniem | user-hardware | Użytkownik pilotem: kafelek Netflix, tytuł z „Kontynuuj oglądanie”, OK, Home. Potem kafelek Moonlighta, gra, Home. Oba w tle. | `A wait --since <mark> LOGS --for "msg=appWindowAttached,data.appId=<nf>" --for "msg=appWindowAttached,data.appId=<moon>" --for "msg=action,data.source=remote,data.kind=home"`. Agent zapisuje pid `msedge.exe` z `profiles\netflix` i pid `Moonlight.exe`. Droga A: przed U5 agent sprawdza `--expect "msg=updateAvailable,data.version=0.1.2:>=1"` od U4. | pass/fail | E14:1 |
| U6 | Przycisk aktualizacji `<V1>` → `<V2>` przy żywych aplikacjach (droga A) (retro 1, 4) | agent-input | Jedno OK na przycisku: pobranie i ekran główny 0.1.2. Droga B: `not-applicable: droga B`. | Warunek: `A check --since "row:U4" --plan <plan> LOGS --expect "msg=updateAvailable,data.version=0.1.2:>=1"`. `A focus --pid <dziecko>`, `press up ok`. Potem `A wait --since <mark> LOGS --timeout 900 --for "msg=updateDownload" --for "msg=updateStaged" --for "msg=applyUpdate" --for "msg=start,data.version~=0.1.2"`, potem `A check --since <mark> LOGS --expect "msg=superviseHandoff:1" --expect "msg=superviseHandoffFailed:0" --expect "msg=updateDownloadFailed:0"`. | pass/fail | E14:1, 2 |
| U7 | Ręczne `<V1>` → `<V2>` przy żywych aplikacjach (droga B) (retro 1) | agent | Ekran główny `<V2>`. Droga A: `not-applicable: droga A`. | `Expand-Archive $env:TEMP\acc14\MediaStation-0.1.1-acc.2-win-x64.zip IR\0.1.1-acc.2`, potem `IR\0.1.1-acc.1\MediaStation.exe --apply-version IR\0.1.1-acc.2`. Potem `A wait --since <mark> LOGS --timeout 300 --for "msg=start,data.version~=0.1.1-acc.2"`, potem `A check --since <mark> LOGS --expect "msg=superviseHandoff:1" --expect "msg=superviseHandoffFailed:0"`. | pass/fail | E14:1 |
| U8 | Handoff 14.2: nowy supervisor poza jobem zadania (DW-356, DW-357) (retro 1) | agent | Nowy supervisor startuje poza jobem (`breakaway: true`) albo stary czeka na niego po odmowie breakaway. | Pass, gałąź 1: `A check --since "row:U6" --plan <plan> LOGS --expect "msg=superviseHandoff,data.breakaway=true:1"` (droga B: `row:U7`). Pass, gałąź 2: `--expect "msg=superviseBreakawayRefused:1" --expect "msg=superviseHandoffWaiting:1"`. Zapis gałęzi i `data.win32Error`. | pass/fail z pomiarem | E14:1 |
| U9 | Netflix i gra przeżywają handoff (DW-392, B6) (retro 1) | agent | Edge Netflixa i Moonlight żyją po handoffie, nowe dziecko je przejmuje, bez nowego startu. | W oknie U6 (droga B: U7): `A check ... --expect "msg=appAdopted:>=1" --expect "msg=appWindowAttached,data.appId=<moon>,data.adopted=true:1" --expect "msg=appLaunch:0"`. Pid `msedge.exe` z `profiles\netflix` i pid `Moonlight.exe` równe pidom z U5. Czerwony wynik: werdykt `rejected` (łamie „Must not change: adopcja żywych aplikacji”). | pass/fail | E14:1, „Must not change” |
| U10 | Netflix i gra po handoffie, ocena | observation | Kafelek Netflixa: ten sam tytuł na pauzie w tym samym miejscu. Kafelek Moonlighta: ta sama sesja gry. | Użytkownik ocenia. | obserwacja | E14:1 |
| U11 | Supervisor `<V2>` żyje 5 min po handoffie (B11) (retro 1) | agent | Po 5 min żyje dokładnie jeden supervisor `<V2>`. Po odmowie breakaway: supervisor `<V2>` i czekający stary, razem dwa. Zadanie wskazuje `<V2>`. | Po 5 min: procesy (Legenda). Liczba `<sup>`: 1 przy gałęzi 1 z U8, 2 przy gałęzi 2. `Get-ScheduledTask MediaStation` akcja wskazuje `<V2>`. Zapis liczby supervisorów (pomiar B11, DW-397). | pass/fail z pomiarem | E14:1 |
| U12 | OK w trakcie dobowego sprawdzenia (DW-380) (retro 4) | agent | Gdy OK z U6 trafiło na biegnące sprawdzenie: sprawdzenie przerwane, pobranie idzie dalej. Gdy nie trafiło: wiersz `not-applicable: wyścig nie wystąpił`. | W oknie U6: `A check ... --allow-empty --expect "msg=updateCheckCancelled,data.reason=download:<n>"`, zapis `n`. Pass przy `n` ≥ 1: `updateDownload` po `updateCheckCancelled` i `msg=updateDownloadFailed:0`. Droga B: `not-applicable: droga B`. | pomiar | E14:2 |
| D1 | Kropka zakładki na TV (bilet 19, 14.12) (retro 11) | observation | Zakładka Netflixa (aplikacja w tle) ma kropkę. Kropka ma co najmniej 24 px od napisu i od prawej krawędzi pigułki i stoi na środku w pionie. Pigułka jest szersza o 36 px (`tab.padding` `0 68px 0 32px`). | Użytkownik ocenia na TV. Agent robi `A screenshot` jako dowód. | obserwacja | E14:6 |
| K1 | Ponowne wejście do Netflixa, 3 razy (bilet 18, 14.11) (retro 8) | agent-input | Po każdym OK na kafelku Netflix wraca na wierzch, a po Home wraca ekran główny. | Warunek: ekran główny na wierzchu, fokus na kafelku Netflix (`A screenshot`). `A focus --pid <dziecko>`, `press ok`, 5 s, `press home`, 3 razy. Potem `A check --since <mark> LOGS --expect "msg=windowCommand,data.type=ActivateWindow:>=3" --expect "msg=windowCommand,data.type=ShowShell:>=3"`. | pass/fail | E14:4 |
| K2 | Pasek zadań i pełny ekran przy ponownym wejściu | observation | Pasek zadań nie był widoczny ani razu. Okno kiosku Netflixa zakrywa cały monitor. | Użytkownik ocenia. | obserwacja | E14:4 |
| H1 | Home S10 fizycznym Home | user-hardware | Home z pilota nad Edge, Moonlightem i pulpitem daje ekran główny, bez ducha `dwm` nad shellem. | `PS tools/check-home-s10.ps1` (kontrola sama prowadzi użytkownika). Pass: kod 0. | pass/fail | E14:3 |
| H2 | Home przy zawieszonym shellu (DW-31, 14.10) (retro 5) | observation | Gdy shell się zawiesi w czasie odbioru: Home z pilota nie otwiera przeglądarki domyślnej, a nad shellem nie ma okna-ducha. Zawieszenia nie da się wywołać na żądanie: bez niego wiersz jest `not-applicable: shell się nie zawiesił`. | Użytkownik ocenia, gdy przypadek wystąpi. | obserwacja | E14:3 |
| H3 | Home po długiej przerwie bez klawisza (DW-333, 14.6, B15) (retro 6) | user-hardware | Po co najmniej 15 min bez klawisza i po Win+L z odblokowaniem: Home i strzałki działają od pierwszego naciśnięcia. | Po przerwie: `A wait --since <mark> LOGS --for "msg=action,data.source=remote,data.kind=home" --for "msg=action,data.source=remote,data.kind=right" --keys "Home, →"`. Zapis liczby `inputHookReregistered` od startu `<V2>` (pomiar; udane odświeżenie nie pisze wpisu, AD-8). | pass/fail z pomiarem | E14:3 |
| H4 | Pilot w strumieniu Moonlight po odświeżaniu hooka (B15) (retro 6) | observation | W grze strzałki, OK, Back i Home z pilota działają jak przed epiką. | Użytkownik ocenia. | obserwacja | E14:3 |
| W1 | Wybudzenie z ekranem głównym, 3 cykle, i 1 cykl z Netflixem (bilet 24, 14.13) (retro 7) | user-hardware | Użytkownik usypia UM760 (Start, Uśpij), czeka 1 min i budzi go pilotem. Po każdym wybudzeniu `ShowShell`. | Na cykl: agent zapisuje procesy `msedge.exe` (linie poleceń) przed uśpieniem i po wybudzeniu. `A wait --since <mark> LOGS --timeout 600 --for "msg=systemResumed" --for "msg=windowCommand,data.type=ShowShell"`. Hint: „Uśpij, potem obudź pilotem”. | pass/fail z pomiarem | E14:3 |
| W2 | Ekran główny na wierzchu po wybudzeniu | observation | Po każdym cyklu W1 ekran główny jest na wierzchu. Nie ma obcego okna Edge („Nowa karta”). | Użytkownik ocenia. Agent zapisuje nowe procesy `msedge.exe` bez `profiles\netflix` z W1 (źródło obcego okna, P14.13 `deferred`). | obserwacja | E14:3 |
| T1 | TV off/on przy otwartej klawiaturze ekranowej (DW-40, 14.7, B16) (retro 9) | user-hardware | Użytkownik: wyszukiwanie Netflixa, przycisk Klawiatura. Potem TV off na 10 s i TV on. OSK przelicza położenie. Ostatni wpis `displayChanged` serii pokazuje pokrycie ekranu. | `A wait --since <mark> LOGS --timeout 300 --for "msg=displayChanged"`. Po 15 s bez nowego wpisu: `A check --since <mark> LOGS --expect "msg=oskRepositioned:>=1"`. Agent czyta ostatni wpis `displayChanged` serii i zapisuje `seq`, `monitor`, `shellDpi`, `shell`, `foreground`. Pass: ostatni wpis ma `shellCovers=true` i `foregroundCovers=true`. Bez TV: `not-applicable: brak TV`. | pass/fail | E14:4 |
| T2 | OSK i kiosk po TV off/on, ocena (B20) | observation | Klawiatura jest cała na ekranie, na monitorze shella, w jego skali. Netflix i ekran główny zakrywają cały ekran. Obraz zgadza się z wpisem z T1. | Użytkownik ocenia. Agent robi `A screenshot`. | obserwacja | E14:4 |
| T3 | Zmiana rozdzielczości i powrót (DW-40, 14.7) (retro 9) | user-hardware | Użytkownik: Win+I, Ekran, rozdzielczość 1920×1080, Zachowaj, potem rozdzielczość pierwotna, potem Home z pilota. | `A wait --since <mark> LOGS --timeout 600 --for "msg=displayChanged:>=2" --for "msg=action,data.source=remote,data.kind=home"`. Agent zapisuje ostatni wpis `displayChanged` przed Home. Pass: `shellCovers=true` (pierwszy plan to Ustawienia, więc `foregroundCovers` jest tylko zapisany). | pass/fail | E14:4 |
| T4 | Ekran główny i kiosk po zmianie rozdzielczości | observation | Po Home ekran główny zakrywa cały ekran. Po wejściu do Netflixa kiosk zakrywa cały ekran, bez czarnych pasów. | Użytkownik ocenia. | obserwacja | E14:4 |
| A1 | Awaria przy Netflixie i grze w tle (DW-321, 14.8, B5) (retro 10) | agent | Netflix na pauzie w tle co najmniej 5 min, Moonlight w tle. Agent zabija dziecko. Supervisor startuje nowe dziecko. Sprzątanie po awarii odcisza procesy z dziennika. | Przed: zapis `DR\audio-muted.json` i zrzut miksera (`A screenshot`). `taskkill /F /PID <dziecko>`. Potem `A wait --since <mark> LOGS --timeout 120 --for "msg=superviseChildExited" --for "msg=readySignaled"`, potem `A check --since <mark> LOGS --expect "msg=audioStaleMuteCleanup:>=1" --expect "msg=audioStaleMuteCleared:>=1" --expect "msg=appLaunch:0"`. Zapis `pid` i `sessions` każdego `audioStaleMuteCleared` i każdego `audioStaleMuteUnrecoverable`. | pass/fail z pomiarem | E14:5 |
| A2 | Czy Windows pamięta wyciszenie procesu (DW-321 pytanie (2), DW-396, B4) (retro 10) | observation | Użytkownik wraca kafelkiem do Netflixa i wznawia odcinek, potem do gry. Oba słychać. Gdy A1 ma wpis z `sessions: 0`: czy ten proces po powrocie sesji jest wyciszony w mikserze. | Użytkownik ocenia słuchem. Agent robi zrzut miksera. Zapis: „Windows pamięta wyciszenie: tak / nie / nie wystąpiło `sessions: 0`”. Wynik „tak” uruchamia RM3 (DW-396). | pomiar | E14:5 |
| C1 | Zły config i nowa wersja w okresie próbnym (DW-376, 14.4) (retro 3) | agent | `<VC>` startuje w okresie próbnym i trafia na błąd configu. Ekran błędu configu. Trzeci nieudany start daje rollback do `<V2>`. | `Expand-Archive` paczki `<VC>` do `IR\0.1.9-config.1`. W `DR\config\apps.json` jeden wpis z nieznanym `type` (daje ekran błędu configu). `IR\<V2>\MediaStation.exe --apply-version IR\0.1.9-config.1`. Potem `A wait --since <mark> LOGS --timeout 900 --for "msg=superviseHandoff" --for "msg=superviseChildConfigBlocked:3" --for "msg=superviseRolledBack"`. `DR\rejected-versions.json` ma `0.1.9-config.1` z `configErrors`. | pass/fail | E14:1 |
| C2 | Ekran błędu configu, ocena | observation | Po C1 na ekranie jest czytelny ekran błędu configu (także w `<V2>`, bo config jest wspólny). | Użytkownik ocenia. | obserwacja | E14:1 |
| C3 | Poprawny config ze starszą datą zapisu czyści odrzucenie (B3, 14.15) (retro 3) | agent | Po poprawie configu `<V2>` daje ekran główny, a `<VC>` znika z listy odrzuconych. Ponowne `--apply-version` `<VC>` kończy okres próbny gotowością. | Usuń zepsuty `DR\config\apps.json`, potem `Copy-Item $env:TEMP\acc14\config-backup\apps.json DR\config\` (nowy plik: czas utworzenia teraz, data zapisu stara, jak plik z pendrive'a). Nie nadpisuj w miejscu (DW-399). Gdy ekran główny nie wróci w 30 s: `taskkill /F /PID <dziecko>`. Potem `A wait --since <mark> LOGS --timeout 300 --for "msg=superviseRejectCleared,data.reason=configChanged"`; `rejected-versions.json` bez `0.1.9-config.1`. Potem `IR\<V2>\MediaStation.exe --apply-version IR\0.1.9-config.1` i `A wait --since <mark2> LOGS --timeout 300 --for "msg=start,data.version~=0.1.9-config.1" --for "msg=superviseProbationEnded"`. | pass/fail | E14:1 |
| R1 | Zepsuta wersja w okresie próbnym, pierwszy nieudany start (DW-328) (retro 2) | agent | `<VX>` bez `shell\index.html` nie daje gotowości. Po pierwszym nieudanym starcie `probation.json` ma `failedStarts: 1`. | `Expand-Archive` paczki `<VX>` do `IR\0.1.9-broken.1`, usuń `IR\0.1.9-broken.1\shell\index.html`. `IR\0.1.9-config.1\MediaStation.exe --apply-version IR\0.1.9-broken.1`. Potem `A wait --since <mark> LOGS --timeout 600 --for "msg=superviseHandoff" --for "msg=superviseShutdownOrder,data.level=1023" --for "msg=superviseChildStarted:2"`. `DR\probation.json`: `version` `0.1.9-broken.1`, `rollbackTo` `0.1.9-config.1`, `failedStarts` 1. | pass/fail | E14:1 |
| R2 | Restart Windows w czasie drugiego startu (B1, 14.14) (retro 2) | user-hardware | Zaraz po R1, gdy drugi start `<VX>` trwa: użytkownik restartuje Windows (Start, Uruchom ponownie) i loguje się. | `A wait --since "row:R1" --plan <plan> LOGS --timeout 900 --for "msg=superviseProbationResumed,data.version=0.1.9-broken.1,data.failedStarts=1"`. Hint: „Uruchom ponownie Windows teraz, potem zaloguj się”. | pass/fail | E14:1 |
| R3 | Okres próbny po restarcie, licznik bez zmiany (B1, B13) (retro 2) | agent | Restart nie dodał nieudanego startu i nie dał rollbacku. Plik próby był czytelny przy logowaniu. | Zaraz po wpisie z R2: `DR\probation.json` `failedStarts` 1. `A check --since "row:R1" --plan <plan> LOGS --allow-empty --expect "msg=superviseRollback:0" --expect "msg=superviseProbationUnreadable:0"`. Zapis, czy jest `superviseSessionEnded` z `reason=shutdown` (proces może skończyć się przed wpisem, AD-17). | pass/fail | E14:1 |
| R4 | Wylogowanie w czasie startu (B1, 14.14) (retro 2) | user-hardware | Gdy start `<VX>` po R2 trwa: użytkownik wylogowuje się i loguje. | `A wait --since "row:R2" --plan <plan> LOGS --timeout 900 --for "msg=superviseProbationResumed,data.version=0.1.9-broken.1"`. Hint: „Wyloguj się teraz, potem zaloguj”. | pass/fail | E14:1 |
| R5 | Okres próbny po wylogowaniu | agent | Wylogowanie nie dodało nieudanego startu. | Zaraz po wpisie z R4: `failedStarts` w `probation.json` równy wartości przed wylogowaniem (1, albo 2, gdy start po R2 skończył się przed wylogowaniem; agent zapisuje wartość przed hintem R4). `A check --since "row:R2" --plan <plan> LOGS --allow-empty --expect "msg=superviseRollback:0" --expect "msg=superviseProbationUnreadable:0"`. Zapis `superviseSessionEnded,data.reason=logoff`, jeśli jest. | pass/fail | E14:1 |
| R6 | Trzeci nieudany start daje rollback | agent | Bez dotyku: po trzecim nieudanym starcie łącznie MediaStation wraca do `0.1.9-config.1` z ekranem głównym. `<VX>` jest na liście odrzuconych. | `A wait --since "row:R4" --plan <plan> LOGS --timeout 900 --for "msg=superviseRollback" --for "msg=superviseRolledBack" --for "msg=start,data.version~=0.1.9-config.1" --for "msg=readySignaled"`. `rejected-versions.json` ma `0.1.9-broken.1`. `probation.json` nie istnieje. | pass/fail | E14:1, „Must not change” |
| Z1 | Sprzątanie i powrót na `<V2>` | agent | Config z P0.7 przywrócony. Produkt wraca z `0.1.9-config.1` na `<V2>` i biegnie z zadania. Stan końcowy zapisany. | Porównanie `DR\config\` z kopią P0.7 (treść plików). Gdy `IR\<V2>` nie istnieje (sprzątanie zostawia tylko bieżącą i poprzednią wersję): droga A `gh release download v0.1.2 -p "*.zip" -D $env:TEMP\acc14`, droga B zip z P0.5; potem `Expand-Archive` do `IR\<V2>`. `IR\0.1.9-config.1\MediaStation.exe --apply-version IR\<V2>`, potem `A wait --since <mark> LOGS --timeout 300 --for "msg=start,data.version~=<V2>" --for "msg=superviseProbationEnded"`. Zapis: akcja zadania wskazuje `<V2>`, lista `IR\`, `rejected-versions.json`, brak `probation.json`, liczba `<sup>` równa 1. `A overlay stop`. | pass/fail | — |

### Dlaczego każdy scenariusz

- **G1–G3.** Kontrole w izolacji pokazują, że instalacja, Updater i supervisor z HEAD działają jak przed epiką, zanim odbiór dotknie prawdziwej instalacji. Czerwona bramka to regresja „Must not change”.
- **U1, U3.** Pierwsza aktualizacja z wydanej 0.1.0 to droga, którą przejdzie każda instalacja. U3 mierzy znane ryzyko starej drogi. Bez pomiaru nie wiadomo, czy po aktualizacji z 0.1.0 trzeba się wylogować.
- **U2.** Zastępuje U1 na drodze B. Bez niej odbiór nie ma wersji z kodem epiki.
- **U4.** Supervisor z zadania biegnie w prawdziwym jobie instancji. Tylko wtedy U8 i U9 sprawdzają DW-356 i DW-392. Wpis `superviseShutdownOrder` dowodzi, że 14.14 działa w tej wersji.
- **U5–U11.** Rdzeń epiki: po przełączeniu wersji zawsze żyje supervisor, a aplikacje w tle przeżywają. Porażka zostawia Elizę przed pulpitem albo zamyka jej film. Retro: czerwony wynik to `rejected`.
- **U12.** DW-380 to wyścig, którego nie da się ustawić ręcznie. Wiersz zapisuje go, gdy wystąpi. Dowód główny to test 14.5.
- **D1.** Jedyny wpis o wyglądzie. Test Vitest mierzy odstępy, ale ocenę na TV daje tylko oko.
- **K1–K2.** Bilet 18 ma przyczynę z odczytu kodu, bez pomiaru (P14.11). Tylko prawdziwy Edge pokazuje, czy pasek zadań zostaje schowany.
- **H1–H4.** Home to obietnica produktu. Kontrola S10 łapie ducha `dwm`. Przerwa bez klawisza sprawdza odświeżanie hooka (14.6). H4 sprawdza, czy odświeżanie nie psuje klawiszy w grze (B15).
- **W1–W2.** Bilet 24 ma nieznane źródło obcego okna. Cykle zapisują procesy Edge, więc nawet porażka daje dane do poprawki.
- **T1–T4.** DW-40 czeka na TV od 2026-10-30. Prawdziwe `OskWindow.Reposition` nie ma testu, który teraz biegnie (B20). Wpis `displayChanged` może być sprzed zmiany rozmiaru okien (B16), więc obraz go potwierdza.
- **A1–A2.** Pomiar decyduje o DW-396 (RM3). Bez niego nie wiadomo, czy wpis naprawczy jest potrzebny.
- **C1–C3.** DW-376 i B3: zły config nie może na stałe zablokować wersji. C3 sprawdza plik z pendrive'a (14.15).
- **R1–R6.** DW-328 i B1: restart albo wylogowanie w okresie próbnym nie może zgubić drogi powrotu ani dać fałszywego rollbacku. AD-17 („Dowód w odbiorze”) kieruje ten dowód do tego odbioru.
- **Z1.** Odbiór zmienia prawdziwą instalację i config. Z1 zostawia produkt w stanie do codziennego użycia.

## Uwagi

- **Funkcje pokazane tylko wstrzykniętym wejściem.** Przycisk aktualizacji (U1, U6) i ponowne wejście do Netflixa (K1). Pilot nie jest tu dowodem. Wiersze pilota, wybudzenia, TV i restartu są `user-hardware`.
- **U5 jest `user-hardware` z innego powodu.** Tytuł na koncie Netflix wybiera użytkownik, nie agent (Notes epiki 13, 2026-11-27; konto jest prawdziwe). Agent nie naciska OK nad Netflixem w tym planie.
- **Kolejność dróg wersji.** Droga A: `v0.1.1` przed U1, `v0.1.2` po U3 i przed U4. Gdy `v0.1.2` istnieje przed U1, U1 i U3 dają 0.1.2, a U6 nie ma czego zaoferować: wtedy U6 i U12 są `not-applicable`, a U7 biegnie z paczką `0.1.2-acc.1`.
- **Sprawdzenie aktualizacji** biegnie przy starcie i co 24 h. Po publikacji `v0.1.2` oferta przychodzi przy logowaniu z U4. Gdy U4 był przed publikacją: agent zabija `<dziecko>`, supervisor je restartuje, a start daje nowe sprawdzenie.
- **Wersje z sufiksem.** `<VC>` i `<VX>` mają sufiks `-config.1` i `-broken.1`. Wpis na liście odrzuconych dla nich nigdy nie zablokuje prawdziwego wydania. `superviseCleanup` zostawia tylko bieżącą i poprzednią wersję w `IR\`. Wersja `0.1.9-*` nie może zostać bieżąca po odbiorze: jest wyższa niż prawdziwe wydania 0.1.3–0.1.8, więc Updater by ich nie zaoferował. Dlatego Z1 wraca na `<V2>`.
- **C3 i DW-399.** Kopia nowego pliku działa. Nadpisanie istniejącego pliku w miejscu (także „Zamień” w Explorerze) nie zmienia żadnego czasu, który czyta stempel configu. To DW-399, poza zakresem.
- **R2 i R4, czas.** Nieudany start `<VX>` trwa do 120 s plus backoff. Okno na restart jest więc szerokie. Gdy trzeci start skończy się przed R4, R4 i R5 są `not-applicable: okres próbny się skończył`, a R6 jest już spełniony.
- **Bez TV** (P0.8): T1–T4 są `not-applicable: brak TV`. Wtedy DW-40 zostaje `open` i dostaje nowego właściciela.
- **Pytania** tylko przy zamkniętej klawiaturze ekranowej i w stanie neutralnym, zwykłym tekstem.
- **Niesprawdzone wpisy logu** (z kodu na `2bea4113`, żaden log nie ma przebiegu z kodem epiki): `superviseHandoff` (`breakaway`, `supervisorPid`), `superviseBreakawayRefused` (`win32Error`), `superviseHandoffWaiting`, `superviseHandoffFailed`, `superviseShutdownOrder` (`level`, `flags`), `superviseSessionEnded` (`pid`, `exitCode`, `reason`), `superviseProbationResumed` (`version`, `rollbackTo`, `failedStarts`), `superviseProbationUnreadable`, `superviseProbationEnded`, `superviseChildConfigBlocked`, `superviseRejectCleared` (`versions`, `reason`), `superviseRollback`, `superviseRolledBack`, `superviseChildStarted`, `superviseChildExited`, `readySignaled`, `updateAvailable`, `updateDownload`, `updateStaged`, `updateDownloadFailed`, `updateCheckCancelled` (`reason`), `applyUpdate`, `displayChanged` (`seq`, `monitor`, `shellDpi`, `shell`, `foreground`, `shellCovers`, `foregroundCovers`), `oskRepositioned`, `systemResumed`, `windowCommand` (`type`), `audioStaleMuteCleanup`, `audioStaleMuteCleared` (`pid`, `sessions`), `audioStaleMuteUnrecoverable`, `appAdopted`, `appWindowAttached` (`adopted`), `inputHookReregistered`. Pierwszy wiersz, który ich używa, sprawdza pole w logu. Złe pole to błąd planu, nie porażka produktu.
- **14.10 nie pisze wpisu logu** (`DisableProcessWindowsGhosting`, decyzja planu 14.10): H1 i H2 oceniają tylko skutek.

### Czego nie sprawdzono na żywo przed odbiorem

Żaden wpis 14.1–14.15 nie biegł na prawdziwym sprzęcie: kontrole na żywo są wyłączone od 2026-11-29, a dowodem były testy (`master` `7afaaeec`: 5667 zielonych). Nie sprawdzono:
- handoffu i rollbacku w prawdziwym jobie zadania Task Scheduler, w tym breakaway i przeżycia Edge i Moonlight (DW-356, DW-357, DW-392);
- restartu Windows i wylogowania w okresie próbnym oraz kolejności zamykania `0x3FF` (DW-328, 14.14);
- błędu configu z prawdziwym plikiem skopiowanym ze starszą datą zapisu (DW-376, 14.15);
- przycisku aktualizacji z prawdziwym wydaniem GitHub w trakcie sprawdzenia (DW-380);
- Home przy zawieszonym shellu, po cichej utracie hooka i po wybudzeniu z obcym oknem Edge (DW-31, DW-333, bilet 24);
- paska zadań przy ponownym wejściu do prawdziwego Edge (bilet 18; przyczyna z odczytu kodu);
- OSK i kiosku po TV off/on na HDMI i po zmianie rozdzielczości (DW-40; testy Desktop `OskWindowPlacementTests` nie biegną);
- dźwięku po awarii z prawdziwym mikserem Windows (DW-321, DW-396);
- kropki zakładki na TV (bilet 19).

### Decyzje (auto), które możesz uchylić

- E14 (Sofia): DW-380 w zakresie, DW-383 (moment zastosowania wersji w trakcie seansu) poza zakresem.
- E14 (Sofia): bilety 18 i 19 w zakresie; 13 wpisów w jednej epice; bez tracer bulleta; sweep 14.9 na końcu bez zestawu end-to-end.
- E14 (Sofia): każdy żywy punkt wpisów to `not-applicable: live checks off`, a prawdziwe użycie idzie do tego odbioru.
- 14.1 (Winston): AD-17 punkty (1)–(4) (breakaway, dowód życia 30 s, plik próby, kody wyjścia i błąd configu) i AD-8 punkty (5)–(6) (odświeżanie hooka co 10 s, wyłączenie ghostingu okien).
- 14.2 (Winston, Dev): po odmowie breakaway jeden zwykły start, a stary supervisor czeka na koniec nowego (dwa supervisory naraz, U11).
- 14.3 D6: nowy wpis logu `superviseProbationResumed`; D7: licznik z pliku powyżej limitu ucięty do 3.
- 14.4 D5: lista odrzuconych czyszczona przy każdej gotowości, także poza okresem próbnym.
- 14.5: pobranie przerywa trwające sprawdzenie aktualizacji, a przerwane sprawdzenie nie wysyła oferty.
- 14.6 (Epic lead za planem): AD-8 wygrywa z `verify` wpisu, więc udane odświeżenie hooka nie pisze wpisu w logu; okno ślepe do 10 s.
- 14.7: jeden wpis `displayChanged` na zdarzenie, bez wygładzania serii; `Covers` znaczy „prostokąt zawiera monitor”.
- 14.8: dziennik trzyma pid wyciszonego procesu bez sesji do odciszenia albo końca reguły.
- 14.10: `DisableProcessWindowsGhosting` w `App.OnStartup`, bez wpisu logu.
- 14.11: `SW_SHOWNOACTIVATE` tylko dla okna kiosku Chromium (`Chrome_WidgetWin_*`, także Electron: DW-398); przyczyna bez pomiaru.
- 14.12 (Epic lead, Sally): padding pigułki zakładki `0 68px 0 32px`, kropka `right: 28px`; pigułka szersza o 36 px; DESIGN.md zmieniony w worktree wpisu.
- 14.13: każde wybudzenie bez aplikacji w `Foreground` wysyła jedno `ShowShell`.
- 14.14 (Winston): koniec sesji Windows nie jest nieudanym startem; supervisor ma poziom zamykania `0x3FF` z `SHUTDOWN_NORETRY`.
- 14.15: stempel configu z trzech czasów (zapis pliku, utworzenie pliku, zapis folderu); nadpisanie w miejscu poza zakresem (DW-399).
- Epic lead: dwa Ticket leady naraz przy wyłączonych kontrolach na żywo (skill mówi „jeden naraz”).
- Epic lead: konflikty `build-metrics.jsonl` i `NativeMethods.txt` rozwiązane sumą wierszy, bez ponownej budowy.
- Epic lead: kontrola scalenia 14.12 przyjęta mimo czerwonych DW-348 i DW-395 (gałąź bez C#).
- Epic lead: Sofia nie przeglądała wpisów zależnych od 14.1, bo Winston nie zmienił zakresu.
- Retro: RM1 i RM2 zbudowane przed odbiorem (14.14, 14.15), RM3 czeka na pomiar A2 (DW-396), RM4 to backlog (DW-397, DW-398).
- Ten plan: droga A zalecana; wersje testowe `0.1.9-config.1` i `0.1.9-broken.1`; U12 i H2 jako `not-applicable`, gdy przypadek nie wystąpi; U5 wybiera użytkownik, nie agent.

## Kryterium odbioru

- **Muszą przejść:** U4, U8, U9, U11 i U6 (droga A) albo U7 (droga B); C1, C3; R1–R3, R6; G1–G3; K1; H1, H3; W1; A1; Z1. Droga A dodatkowo U1.
- **Zmienia werdykt na `rejected`** (retro, „Werdykt odbioru”): czerwony wynik w punktach 1–3 listy retro, czyli U4, U6/U7, U8, U9, U11, C1, C3, R1–R6. Zgubiony Edge albo Moonlight przy handoffie (U9, DW-392) też, bo łamie „Must not change”.
- **Mogą być `not-applicable` z powodem:** U1, U3, U6, U12 (droga B); U2, U7 (droga A); U12 (wyścig nie wystąpił); H2 (shell się nie zawiesił); T1–T4 (brak TV); R4, R5 (okres próbny skończył się wcześniej); G1–G3 (użytkownik nie zgodził się na bramki).
- **Pomiary, bez porażki:** U3, U12, A2. A2 decyduje o RM3 (DW-396).
- **Obserwacje:** U10, D1, K2, H2, H4, W2, T2, T4, C2. Decyduje słowo użytkownika.
- **Decyzje, nie porażki:** U3 (stara droga z 0.1.0 zgubiła supervisora: znane ryzyko AD-17); U8 gałąź 2 (odmowa breakaway); A2 „tak”.
- Czerwony wiersz poza listą `rejected` daje nowy wpis w `deferred-work.md` i wpis naprawczy. Użytkownik decyduje, czy epika jest „accepted” mimo niego.
- „Accepted” znaczy: Sofia zamyka epic-daily-use, DW-40 i DW-392 dostają `done` albo nowego właściciela według T1–T4 i U9, a MVP jest gotowe do codziennego użycia pod TV.

## Wyniki

| # | Result | Evidence |
|---|---|---|
| P0 | | |
| G1 | | |
| G2 | | |
| G3 | | |
| U1 | | |
| U2 | | |
| U3 | | |
| U4 | | |
| U5 | | |
| U6 | | |
| U7 | | |
| U8 | | |
| U9 | | |
| U10 | | |
| U11 | | |
| U12 | | |
| D1 | | |
| K1 | | |
| K2 | | |
| H1 | | |
| H2 | | |
| H3 | | |
| H4 | | |
| W1 | | |
| W2 | | |
| T1 | | |
| T2 | | |
| T3 | | |
| T4 | | |
| A1 | | |
| A2 | | |
| C1 | | |
| C2 | | |
| C3 | | |
| R1 | | |
| R2 | | |
| R3 | | |
| R4 | | |
| R5 | | |
| R6 | | |
| Z1 | | |

## Szybki odbiór, 2026-11-30, HEAD `040948df`, UM760

Użytkownik wybrał tryb szybki (2026-11-30). Użytkownik sam klika i sam wpisuje polecenia. Agent niczego nie pokazuje, nie naciska i nie uruchamia na żywo. Werdyktem jest raport użytkownika. Po raporcie agent czyta logi (tylko odczyt) i dopisuje wpisy logu jako dowód. Plan interaktywny wyżej zostaje bez zmian jako źródło szczegółów (wiersze G, U, D, K, H, W, T, A, C, R).

Droga wersji: B (paczki z HEAD, bez tagu i bez push). Paczki zbudował agent 2026-11-30: `tools/package.ps1` z HEAD `040948df` (kod epiki od `7afaaeec`), kod 0 każda, w `%TEMP%\acc14`: `0.1.1-acc.1`, `0.1.1-acc.2`, `0.1.9-config.1`, `0.1.9-broken.1`. Wydanie z tagiem (droga A) jest opcjonalne w Q12, z decyzją użytkownika.

Skróty w poleceniach (PowerShell, z katalogu repo): `$ir = "$env:LOCALAPPDATA\Programs\MediaStation"`, `$dr = "$env:LOCALAPPDATA\MediaStation"`, `$pk = "$env:TEMP\acc14"`. Zabicie procesu dziecka (MediaStation bez `--supervise`): `Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'" | ? { $_.CommandLine -notmatch '--supervise' } | % { Stop-Process -Id $_.ProcessId -Force }`.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Wersja z kodem epiki | Skrypt instaluje `0.1.1-acc.1` obok `0.1.0` i przepina zadanie „MediaStation”. Po wylogowaniu i zalogowaniu ekran główny `0.1.1-acc.1` pojawia się sam. | `Copy-Item -Recurse $dr\config $pk\config-backup` (kopia configu do Q9). `powershell -NoProfile -ExecutionPolicy Bypass -File tools/install.ps1 -Package $pk\MediaStation-0.1.1-acc.1-win-x64.zip`. Wyloguj się, zaloguj, nic nie dotykaj. | E14:7 |
| Q2 | Nowa wersja przy żywym Netflixie i grze (retro 1) | Po przełączeniu na `0.1.1-acc.2` ekran główny nowej wersji wraca w ok. 30 s. Netflix i gra żyją: kafelek Netflixa daje ten sam odcinek na pauzie w tym samym miejscu, kafelek Moonlighta tę samą sesję gry. Po 5 min działa jeden supervisor. | Pilotem: Netflix, odcinek z „Kontynuuj oglądanie”, odtwarzanie, Home. Moonlight, gra, Home. Potem `Expand-Archive $pk\MediaStation-0.1.1-acc.2-win-x64.zip $ir\0.1.1-acc.2` i `& $ir\0.1.1-acc.1\MediaStation.exe --apply-version $ir\0.1.1-acc.2`. Wróć pilotem do Netflixa i do gry. Po 5 min `@(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe' AND CommandLine LIKE '%--supervise%'").Count` i podaj liczbę. | E14:1 |
| Q3 | Dźwięk po awarii (retro 10) | Po zabiciu MediaStation ekran główny wraca sam w kilka sekund. Netflix i gra żyją. Po powrocie na kafelek słychać Netflixa i grę. Mikser Windows nie pokazuje wyciszonego `msedge` ani `Moonlight`. | Netflix na pauzie w tle co najmniej 5 min, gra w tle. Zabij proces dziecka (polecenie wyżej). Pilotem: Netflix, wznów odcinek, posłuchaj; Home; gra, posłuchaj. `Win+R`, `sndvol`: sprawdź wyciszenia. | E14:5 |
| Q4 | Kropka zakładki (retro 11) | Zakładka aplikacji w tle ma kropkę. Kropka ma wyraźny odstęp od napisu i od prawej krawędzi pigułki i stoi na środku w pionie. Pigułka jest trochę szersza niż przed epiką. | Na ekranie głównym, z Netflixem w tle, popatrz na zakładkę Netflixa na TV. | E14:6 |
| Q5 | Ponowne wejście do Netflixa (retro 8) | Przy każdym wejściu do Netflixa z kafelka pasek zadań Windows jest niewidoczny, a Netflix zakrywa cały ekran. | 3 razy: OK na kafelku Netflix, 5 s, Home. | E14:4 |
| Q6 | Home zawsze działa (retro 5, 6) | Po długiej przerwie bez klawisza i po zablokowaniu ekranu Home i strzałki działają od pierwszego naciśnięcia. W grze Moonlight strzałki, OK, Back i Home z pilota działają jak przed epiką. Gdy shell się zawiesi, Home nie otwiera przeglądarki. | Zostaw pilota na co najmniej 15 min. Naciśnij Home, potem →. `Win+L`, odblokuj, Home. W grze: strzałki, OK, Back, Home. Zawieszonego shella nie da się wywołać: napisz tylko, jeśli wystąpił. | E14:3 |
| Q7 | Wybudzenie (retro 7) | Po każdym wybudzeniu ekran główny jest na wierzchu. Nie ma okna Edge „Nowa karta” ani innego obcego okna. | 3 razy: Start, Uśpij, 1 min, obudź pilotem. Raz to samo z Netflixem na pierwszym planie. | E14:3 |
| Q8 | TV off/on i rozdzielczość (retro 9) | Po wyłączeniu i włączeniu TV klawiatura ekranowa jest cała na ekranie, a Netflix i ekran główny zakrywają cały ekran. Po zmianie rozdzielczości i powrocie ekran główny i Netflix zakrywają cały ekran, bez czarnych pasów. | Netflix, wyszukiwanie, przycisk Klawiatura. TV off na 10 s, TV on. Popatrz na klawiaturę i obraz. Potem `Win+I`, Ekran, rozdzielczość 1920×1080, Zachowaj, potem rozdzielczość pierwotna, Home z pilota, wejdź do Netflixa. Bez TV napisz „brak TV”. | E14:4 |
| Q9 | Zły config w okresie próbnym (retro 3) | Nowa wersja z zepsutym configiem pokazuje ekran błędu configu. Po kilku minutach MediaStation sama wraca do `0.1.1-acc.2` (ekran błędu zostaje, bo config jest wspólny). Po poprawie configu plikiem ze starszą datą zapisu wraca ekran główny, a nowa wersja nie jest już zablokowana. | `Expand-Archive $pk\MediaStation-0.1.9-config.1-win-x64.zip $ir\0.1.9-config.1`. `Add-Content $dr\config\apps.json "x"`. `& $ir\0.1.1-acc.2\MediaStation.exe --apply-version $ir\0.1.9-config.1`. Czekaj na powrót (do ok. 10 min). `Get-Content $dr\rejected-versions.json` ma `0.1.9-config.1`. Popraw: `Remove-Item $dr\config\apps.json; Copy-Item $pk\config-backup\apps.json $dr\config\` (nie „Zamień” w Explorerze). Zabij proces dziecka. Ekran główny wraca. `Get-Content $dr\rejected-versions.json` nie ma `0.1.9-config.1`. Potem `& $ir\0.1.1-acc.2\MediaStation.exe --apply-version $ir\0.1.9-config.1`: ekran główny `0.1.9-config.1`. | E14:1 |
| Q10 | Restart i wylogowanie w okresie próbnym (retro 2) | Zepsuta wersja nie startuje. Restart Windows i wylogowanie w tym czasie nie liczą się jako nieudany start: licznik w `probation.json` się nie zmienia. Po trzecim nieudanym starcie MediaStation sama wraca do `0.1.9-config.1` z ekranem głównym. | `Expand-Archive $pk\MediaStation-0.1.9-broken.1-win-x64.zip $ir\0.1.9-broken.1`. `Remove-Item $ir\0.1.9-broken.1\shell\index.html`. `& $ir\0.1.9-config.1\MediaStation.exe --apply-version $ir\0.1.9-broken.1`. Co minutę `Get-Content $dr\probation.json`. Gdy `failedStarts` ma 1: od razu Uruchom ponownie Windows, zaloguj się, od razu `Get-Content $dr\probation.json` (zapisz `failedStarts`). Potem od razu wyloguj się, zaloguj, znowu `Get-Content $dr\probation.json`. Potem nic nie dotykaj, aż wróci ekran główny (do ok. 15 min). Na końcu `Test-Path $dr\probation.json` (False) i `Get-Content $dr\rejected-versions.json` (ma `0.1.9-broken.1`). | E14:1 |
| Q11 | Powrót na wersję codzienną | MediaStation wraca na `0.1.1-acc.2` i startuje z zadania. | Gdy nie ma `$ir\0.1.1-acc.2`: `Expand-Archive $pk\MediaStation-0.1.1-acc.2-win-x64.zip $ir\0.1.1-acc.2`. `& $ir\0.1.9-config.1\MediaStation.exe --apply-version $ir\0.1.1-acc.2`. Wyloguj się, zaloguj. `(Get-ScheduledTask MediaStation).Actions.Execute` wskazuje `0.1.1-acc.2`. | — |
| Q12 | Przycisk aktualizacji z prawdziwym wydaniem (twoja decyzja; retro 1, 4) | Przy nowszym wydaniu na ekranie głównym jest przycisk „Zaktualizuj”. Jedno OK: „Pobieram aktualizację…”, potem ekran główny `0.1.1`. Netflix i gra w tle żyją po przełączeniu. | Tylko jeśli chcesz opublikować wydanie: `git push origin master`, `git tag v0.1.1`, `git push origin v0.1.1`, czekaj, aż `gh release view v0.1.1` pokaże zip i `.sha256`. Netflix i gra w tle. Zabij proces dziecka (sprawdzenie aktualizacji biegnie przy starcie). Na ekranie głównym ↑ z rzędu zakładek, OK raz. Wróć do Netflixa i gry. Bez decyzji napisz „pomijam”. | E14:1, 2 |

Kryterium szybkiego odbioru: werdykt daje użytkownik. Porażka Q2, Q9, Q10 albo Q12 (przełączenie wersji, okres próbny, błąd configu, zgubiony Netflix albo gra przy przełączeniu) daje `not accepted` do czasu poprawki (retro, „Werdykt odbioru”). Punkt bez sprzętu, bez decyzji albo bez okazji to `n/a` z powodem, nie porażka. Każda inna porażka daje nowy wpis w `deferred-work.md` i wpis naprawczy, a użytkownik decyduje, czy przyjmuje epikę mimo niej. „Accepted” pozwala Sofii zamknąć epikę.

| # | Result | Evidence |
|---|---|---|
| Q1 | pass (2026-11-30, HEAD 040948df) user: działa | user: "Q1. Działa" |
| Q2 | pass (2026-11-30, HEAD 040948df) user: działa; 2 supervisory po 5 min = gałąź odmowy breakaway (oczekiwane, U8 gałąź 2, U11) | user: "Q2. działa, output po ostatniej komendzie to 2". Log 2026-11-30: superviseBreakawayRefused {win32Error: 5}; superviseHandoff {fromVersion 0.1.1-acc.1, toVersion 0.1.1-acc.2, breakaway: false}; superviseHandoffWaiting {supervisorPid 12528}; appAdopted netflix rootPid 15452 (ten sam co appWindowAttached 17:52); appWindowAttached moonlight-pc rootPid 15580 adopted=true; superviseProbationEnded 0.1.1-acc.2 failedStarts 0. Procesy: supervisor 0.1.1-acc.1 (pid 5456, z zadania) jest rodzicem supervisora 0.1.1-acc.2 (pid 12528). Job zadania nie pozwala na breakaway, więc stary czeka i job żyje: DW-392 nie zachodzi na tej drodze. |
| Q3 | pass (2026-11-30, HEAD 040948df) user: działa; pomiar DW-396 (sesja bez procesu, sessions: 0) nie wystąpił | user: "Q3 działa". Log 2026-11-30 18:04: superviseChildStarted {pid 4468}; start 0.1.1-acc.2; appAdopted netflix rootPid 15452 (ten sam proces); readySignaled; audioStaleMuteKeptByRule dla pid 11260, 14104 (root 15452, Edge) i 15580 (Moonlight); audioStaleMuteCleanup {entries 3, cleared 0, kept 3, unrecoverable 0}: obie aplikacje w tle zostają wyciszone przez regułę i wracają z dźwiękiem na pierwszym planie. Brak audioStaleMuteCleared z sessions: 0, więc pytanie (2) DW-321 / DW-396 bez odpowiedzi. |
| Q4 | pass (2026-11-30, HEAD 040948df) user: kropka ma prawidłowe odstępy i ułożenie; uwaga nieblokująca: zakładka bez kropki zostawia miejsce na kropkę, DW-400 (backlog) | user: "Q4. Kropka ma prawidłowe odstępy i ułożenie, ale zauważyłem, że zakładka bez kropki jest niepotrzebnie dłuższa od prawej strony [...] tak jakby miała zostawione miejsce na kropkę, która może się tam kiedyś pojawić. Nie chcę tak. Zakładka bez kropki ma mieć szerokość tylko na tekst który się w niej zawiera [...] To nie jest coś blokującego zatwierdzenie odbioru, ale powinniśmy dodać w backlogu zadanie na poprawę tego kiedyś." Zrzut użytkownika: zakładki Video i Game z kropką, aktywna Audio bez kropki z pustym miejscem po prawej. |
| Q5 | pass (2026-11-30, HEAD 040948df) user: działa | user: "Q5. Działa" |
| Q6 | pass (2026-11-30, HEAD 040948df) user: działa; długiej przerwy (15 min) w logu nie ma, najdłuższa 5,7 min | user: "Q6 działa"; user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam.". Log 2026-11-30 18:08–18:11: action home source=remote i strzałki od pierwszego naciśnięcia; inputHookReregistered: 0. Przerwa bez klawisza od instalacji 0.1.1-acc.1 najwyżej 343 s (17:58:33–18:04:17), więc cicha utrata hooka po długiej bezczynności (DW-333) nie była sprawdzona na żywo. |
| Q7 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |
| Q8 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |
| Q9 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |
| Q10 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |
| Q11 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |
| Q12 | accepted (2026-11-30, HEAD 040948df) user: akceptuje pozostałe punkty; punkt bez osobnego testu i raportu | user: "Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam." |

Werdykt użytkownika (2026-11-30, HEAD `040948df`, UM760): **accepted** dla epic-daily-use. Słowa użytkownika: „Wszystkie pozostałe Q akceptuję. Epikę całościowo akceptuję zatwierdzam.”
