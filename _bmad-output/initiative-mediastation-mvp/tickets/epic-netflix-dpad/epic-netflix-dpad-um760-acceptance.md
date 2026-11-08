---
epic: epic-netflix-dpad
type: acceptance-plan
machine: UM760
base_head: ecc30f9
created: 2026-11-06
replanned: 2026-11-08
status: planned
---

# Odbiór epiki 7 (epic-netflix-dpad) na UM760: plan i scenariusz

Całościowy odbiór UM760 przy granicy epiki (AGENTS.md). Plan przygotowano 2026-11-06 na UM760: polecenie identyfikacji z AGENTS.md dało `COMPUTERNAME` MEDIASTATION, płytę F7BSI, model EliteMini Series. Sesja odbioru powtarza tę identyfikację w P0.1.

**Przebieg 2 (nowy odbiór, `new-pass`), przygotowany 2026-11-08 na UM760** (to samo polecenie identyfikacji: MEDIASTATION, F7BSI, EliteMini Series), `base_head` `ecc30f9`. Przebieg 1 (2026-11-06/07, commity planu `9955068`, `695bcdc`, `45d9f1c`, `ae6c472`) użytkownik przerwał po S8 bez werdyktu (objaw bugu 23 przy S9); jego wyniki zostają niżej jako historia (sekcja „Wyniki: przebieg 1”), a przebieg 2 ma własną, pustą tabelę na końcu pliku. Źródłem zmian jest lista odbioru A23 i Open questions z retrospektywy w wersji 4 (`ecc30f9`, werdykt maszynowy `accepted-with-open-items`, który nie jest akceptacją). Od przebiegu 1 epika dostała wpisy 7.33–7.39: wyjaśnienie bugu 23 (ekran gaśnie przy połączeniu przez hub USB-C, obejście: ekran wprost na HDMI), naprawę kroku 14 kontroli D-pada (OK na `/watch`), ringu po przerysowaniu rzędu (7.35), portu Netflixa 9224 (7.36) oraz bramki scalenia i kroku 17 (7.37–7.39). Produkt (`src/`, `web/page`) jest bez zmian od `3ffc0ca` (`git diff --stat 3ffc0ca HEAD -- src web` pokazuje tylko test `check-recorder.test.ts`).

## Co odbieramy

Do tej pory Netflix na MediaStation otwierał się z pilota, ale dalej był stroną dla myszy: strzałki nic nie robiły, Back nie miał sensu, a wyjście z aplikacji zostawiało grający odcinek. Po tej epice Eliza spędza z Netflixem cały wieczór samym pilotem, tak jak na telewizorze z aplikacją Netflix.

Co Eliza dostaje:

- **Wybór profilu pilotem.** Podświetlenie stoi na ostatnio używanym profilu, a profil nigdy nie wybiera się sam; OK wchodzi.
- **Przeglądanie strzałkami.** Wyraźna ramka chodzi po rzędach, nagłówku, wyszukiwaniu i wynikach, także przy trzymanej strzałce, i nie ucieka z otwartego okna tytułu. Kursor myszy nie przeszkadza.
- **Back jak na TV.** Zamyka okno tytułu, wraca z wyszukiwania i z odtwarzania, a na głównej stronie Netflixa zabiera na ekran główny MediaStation.
- **Oglądanie pilotem.** OK pauzuje i wznawia, lewo i prawo przewijają o 10 s, a „Pomiń czołówkę” i „Następny odcinek” dostają OK, gdy są widoczne. Ekrany „Czy nadal oglądasz?” i koniec serialu mają ramkę na głównym przycisku.
- **Wyjście zatrzymuje odcinek, powrót go wznawia.** Home, inna aplikacja, przełączenie okna z zewnątrz czy uśpienie zatrzymują odtwarzanie; kafelek mówi „W tle · <tytuł>, wstrzymane”, a po powrocie jedno OK gra dalej od tego samego miejsca.
- **Odporność.** Awaria MediaStation przy grającym odcinku nie zostawia martwego pilota; błąd odtwarzacza przeładowuje odcinek w tym samym miejscu; zamknięcie z odtwarzania zwalnia ekran planu.
- **`--smoke netflix`**: jedno polecenie sprawdza na maszynie start, profil, obraz ≥ 1080p bez błędu DRM, pauzę i Back.
- **Ekran, który nie gaśnie.** Przy pierwszym odbiorze ekran po starcie Netflixa zgasł z szumem. Ustalono, że przyczyną jest połączenie przez hub USB-C (ochrona HDCP), nie MediaStation; obejście to ekran podłączony wprost do HDMI UM760. Ten odbiór sprawdza obejście: zimny start, start Netflixa i wybudzenie na ekranie wprost na HDMI.

Projekt tego potrzebuje, bo to pierwszy serwis prowadzony całkowicie pilotem (CAP-8) i wzorzec dla kolejnych. Na tym budują epic-osk (wpisywanie w wyszukiwarce: pole dostaje fokus i sygnał `textFocus` już teraz) i epic-do-oceny (fakty o odtwarzaniu z tytułem serialu i `seriesId`).

Świadomie zostaje na później: klawiatura ekranowa i wpisywanie tekstu (epic-osk), ocena po odcinku (epic-do-oceny), kolejne serwisy (S12, Non-goals), automatyczna obsługa awarii i osobne kody wyjścia smoke (epic-deploy-resilience), metryka kontroli na rzędzie kołowym (DW-128, decyzja A11) i czekanie sześciu kontroli na blokadę pomiaru pauzy (DW-143, sweep epic-osk).

Akceptacja zobowiązuje projekt do ekranu podłączonego wprost do HDMI UM760 jako warunku oglądania Netflixa (jeśli użytkownik chce zostać na hubie, wybudzenie wymaga osobnej story, DW-144; decyzja przy S43), do sterowania stroną wyłącznie przez PageRuntime i driver w TypeScript (AD-6), do zamkniętej listy metod CDP bez `Runtime.enable` (AD-1), do reguły pauzy przy każdym wyjściu i wznowienia przez `action{ok}` (AD-5) oraz do reguły nakładki „każdy przycisk na `/watch` poza chromem odtwarzacza” (7.28), dziś opartej na niezmierzonym DOM. Zmiana tych reguł wymaga decyzji architektonicznej.

## Pokaz (agenda odbioru)

Pokaz ma jedenaście części i trwa wieczór (ok. 2 h bez części 11). Użytkownik wykonuje wszystkie naciśnięcia na pilocie G20S Pro, a ja uruchamiam aplikację, w tle zabijam MediaStation w części 8 i odpowiadam za log. Przed pokazem idą bez prezentacji automatyczne kontrole S1–S4 (ok. 40–60 min; ekran miga, telewizor może być wyłączony; w tym czasie żadna inna sesja nie obciąża procesora, bo S3 mierzy czas). Po nich użytkownik robi zimny restart UM760 (obejście bugu 23 sprawdza się od zimnego startu), potem idzie świeży start S5. Ekran musi być podłączony wprost do HDMI UM760 (P0.5).

1. **Wybór profilu i start na ekranie, który nie gaśnie** (S6–S8, S44). *Co to daje:* rodzina wybiera, kto ogląda, bez myszy, nic nie dzieje się samo, a ekran po starcie Netflixa nie gaśnie ani nie szumi. *Zaproszenie:* „Wciśnij OK na kafelku Netflix, popatrz na obraz i na to, gdzie stoi ramka. Potem wybierz swój profil OK”. *Co powinno być widać:* obraz bez zgaśnięcia i szumu przez pierwszą minutę (to pierwszy start Netflixa po zimnym starcie, czyli sprawdzenie obejścia bugu 23 przy ekranie wprost na HDMI; objaw tutaj otwiera 7.33 na nowo, DW-145); ramka na ostatnio używanym profilu, nic nie wybiera się samo; po OK strona główna Netflixa. Jeśli Netflix sam pominie profile, to też wynik (S8 zapisuje to jako brak bramki).
2. **Przeglądanie strzałkami** (S9–S10). *Co to daje:* szukanie filmu jak na TV. *Zaproszenie:* „Pochodź strzałkami po rzędach, przytrzymaj strzałkę w prawo, przejdź też rzędem, który zawija się w kółko, wejdź do rzędu «Oglądaj dalej», otwórz tytuł OK i spróbuj z niego wyjść strzałkami. Zajrzyj też do wyszukiwania w nagłówku i wciśnij tam OK”. *Co powinno być widać:* jedna wyraźna ramka zawsze widoczna, a gdy Netflix przerysuje rząd, ramka nie znika na dłużej i nie przeskakuje do innego rzędu (DW-154, DW-151, rząd kołowy N6, obserwacja: produkt tego nie loguje); rząd przewija się za ramką, z okna tytułu ramka nie ucieka, kursora nie ma; w wyszukiwaniu pole ożywa dopiero po OK (Netflix może dać polu fokus z opóźnieniem na świeżym wyszukiwaniu, pierwsza strzałka go zdejmuje: to znane, AD-6, epic-osk R1).
3. **Back jak na TV** (S11–S12). *Co to daje:* jeden przycisk „wstecz”, który zawsze robi to, czego się spodziewasz. *Zaproszenie:* „Otwórz tytuł i wciśnij Back. Potem na stronie głównej Netflixa wciśnij Back jeszcze raz”. *Co powinno być widać:* okno tytułu się zamyka; drugi Back zabiera na ekran główny MediaStation. Potem wróć OK na kafelku.
4. **Oglądanie pilotem** (S13–S17). *Co to daje:* pauza, przewijanie i pomijanie czołówki bez wstawania. *Zaproszenie:* „Włącz odcinek serialu z okna tytułu. Wciśnij OK, potem znowu OK, przewiń w prawo i w lewo, a gdy pojawi się «Pomiń czołówkę», wciśnij OK; jeśli zgodzisz się na próbę z czołówką (P0.7), zatrzymaj odcinek w czołówce, wciśnij OK na przycisku pominięcia i przytrzymaj strzałkę w prawo”. *Co powinno być widać:* obraz ostry, dźwięk; OK zatrzymuje i wznawia; strzałki przesuwają o 10 s; przycisk czołówki działa, a po jego kliku przy pauzie strzałki nadal przewijają (DW-148: jeśli nie, to wpis dla Sofii, nie koniec odbioru); na odtwarzaczu nie pojawia się ramka.
5. **Home zatrzymuje odcinek, OK wznawia** (S18–S21). *Co to daje:* wyjście w trakcie odcinka niczego nie gubi. *Zaproszenie:* „W trakcie odcinka wciśnij Home i przeczytaj kafelek Netflixa. Potem OK na kafelku i OK”. *Co powinno być widać:* dźwięk milknie od razu, kafelek „W tle · <tytuł>, wstrzymane”; po powrocie odcinek stoi w tym samym miejscu, a OK go wznawia.
6. **Przełączenie z zewnątrz i wyjście z odcinka** (S22–S25). *Co to daje:* wszystko, co zabiera Netflixa z ekranu, zatrzymuje odcinek, a kafelek nie kłamie. *Zaproszenie:* „Przy grającym odcinku przełącz okno klawiaturą (Alt+Tab), potem wróć OK na kafelku i OK. Teraz wciśnij Back na odcinku, a na stronie głównej Home, i przeczytaj kafelek”. *Co powinno być widać:* Alt+Tab zatrzymuje odcinek; po Back i Home kafelek bez tytułu i bez „wstrzymane”.
7. **Uśpienie** (S26–S28, S43). *Co to daje:* komputer można uśpić w trakcie seansu. *Zaproszenie:* „Włącz odcinek, wciśnij Home i uśpij komputer (Start → Uśpij). Obudź go pilotem po minucie, wejdź na Netflixa OK i wciśnij OK”. *Co powinno być widać:* po wybudzeniu obraz wraca sam (ekran wprost na HDMI, obejście bugu 23; ciemny ekran po wybudzeniu otwiera 7.33 na nowo, DW-145), Netflix bez nowego okna, odcinek na pauzie w tym samym miejscu, OK gra dalej. Na końcu części jedno pytanie do ciebie (S43, DW-144): czy ekran musi zostać na hubie USB-C; jeśli tak, Sofia zrobi z wybudzenia osobną story, jeśli nie, zamknie wpis.
8. **Awaria MediaStation przy grającym odcinku** (S29–S32). *Co to daje:* awaria nie zostawia martwego pilota. *Zaproszenie:* „Włącz odcinek. Zabiję MediaStation; gdy powiem, wciśnij Home. Po restarcie wejdź na kafelek OK, poruszaj strzałkami i wciśnij OK”. *Co powinno być widać:* MediaStation wraca sam, kafelek prowadzi do tego samego Netflixa, pilot działa, odcinek stoi na pauzie i OK go wznawia.
9. **Ekrany przerywające** (S33–S35). *Co to daje:* „Czy nadal oglądasz?”, koniec serialu i limit ekranów obsługuje się pilotem. *Zaproszenie:* „Włącz ostatni odcinek krótkiego serialu i przewiń prawie do końca. Jeśli masz pod ręką dwa inne urządzenia, włącz na nich Netflixa i wejdź tu na odcinek”. *Co powinno być widać:* na każdym takim ekranie ramka na głównym przycisku, strzałki chodzą po przyciskach, OK aktywuje przycisk; po zniknięciu nakładki OK znowu pauzuje. Ekran, którego nie da się wywołać, ma „nie dotyczy”.
10. **Zamknięcie Netflixa i telewizor** (S36–S39). *Co to daje:* czyste wyjście i obraz bez zakłóceń na TV. *Zaproszenie:* „Przy grającym odcinku wciśnij Home, potem na kafelku OK, strzałkę w dół i OK na «Zamknij»; słuchaj głośników. Potem wejdź znowu na Netflixa, wyłącz telewizor na 10 s, włącz go i wciśnij Home”. *Co powinno być widać:* zamknięcie bez urywka dźwięku strony głównej; po starcie Netflixa bez czarnego ekranu i szumu (ekran wprost na HDMI, obejście bugu 23; objaw otwiera 7.33 na nowo, DW-145, DW-59); po wyłączeniu TV Netflix dalej zakrywa cały ekran, a Home wraca (przy monitorze zamiast TV ta część jest „nie dotyczy”).
11. **Pauza na noc przy wygaszonym TV** (S40–S41, opcjonalna). *Co to daje:* film zostawiony na wieczór czeka rano. *Zaproszenie:* „W środku odcinka wciśnij Home, wyłącz telewizor i zostaw tak co najmniej 2 h. Potem wróć OK, OK i obejrzyj kilka minut”. *Co powinno być widać:* odcinek w tym samym miejscu, gra kilka minut bez błędu.

S42 (zamknięcie aplikacji i błędy całego przebiegu) to wiersz `agent`, nie jest prezentowany. Wiersze S43 (decyzja DW-144) i S44 (obraz po zimnym starcie) są nowe w przebiegu 2 i mają numery spoza kolejności, bo wyniki przebiegu 1 zostają pod swoimi numerami; w tabeli stoją w kolejności pokazu (S44 po S6, S43 po S28).

## Źródła

- Epika: `epic-netflix-dpad.md`, Requirements R1–R18, Done when 1–5, Notes (Deferred do odbioru: DW-40, DW-51, DW-59, uśpienie i fixture'y `limit`/`error`, adopcja z AD-10 dla 7.32, decyzja o `profileGate` do potwierdzenia, decyzja o bramce PO wpisu 3 do potwierdzenia, stan konta nieodtwarzalny = „nie dotyczy” z powodem).
- Retro: `epic-netflix-dpad-retrospective.md` (druga wersja, commit `be69c4f`, `accepted-with-open-items`, werdykt maszynowy, nie odbiór): A5 (lista z pierwszej wersji, `11ff866`) i A12 (1)–(6), N2, N5, N6, F2, F4, P5. Behavior verification: Vitest 1 687/1 687, .NET 2 711/2 711, samotesty narzędzi zielone na `7db84ba`; żywe kontrole tylko z planów 7.26–7.32. **Na żywo nie widziano:** fizycznego pilota na Netfliksie, TV, uśpienia, ekranów przerywających, prawdziwego `limit`, „Pomiń czołówkę”, trasy D-padem do `/watch` z tytułem na kafelku, `check-smoke.ps1` i `check-netflix-pause.ps1` po 7.32. To jest zakres odbioru.
- Rejestr `deferred-work.md`, otwarte wpisy odsyłające do odbioru: DW-40 → S39; DW-51 → S18; DW-59 → S38; DW-70 → S31, S32; DW-73 → S21, S41; DW-86 → S35; DW-87 → S6 (Uwagi); DW-89 → S8; DW-95, DW-97 → S16; DW-103 → S22, S26–S32; DW-104 → Uwagi (prawdziwy błąd odtwarzacza tylko gdy wystąpi); DW-105 → S37; DW-106 → S37; DW-111 → poza zakresem (epic-osk); DW-123 → S40, S41; DW-126, DW-129 → S3 (częstość); DW-130…DW-134 → S33–S34, S17; DW-135, DW-136 → S14, S25; DW-142 → S4.
- Skrypty: `tools/check-smoke.ps1`, `check-netflix-pause.ps1`, `check-netflix-dpad.ps1`, kontrole z DW-142; samotesty `check-dpad-verdict.ps1`, `check-checks-module.ps1`, `check-run-entries.ps1`, `check-home-s10.ps1 -SelfTest`, `check-netflix-preflight.ps1 -SelfTest` w P0.3.
- Wzór: `epic-browserhost/epic-browserhost-um760-acceptance.md`.
- Przebieg 2 (2026-11-08): retro w wersji 4 (`ecc30f9`, `accepted-with-open-items`, werdykt maszynowy): lista odbioru A23 (punkty 1–10) i Open questions; Notes epiki z 2026-11-07 i 2026-11-08 (wpisy 33–39, decyzje `(auto)`); wpisy rejestru DW-144, DW-145, DW-147, DW-148, DW-151, DW-154, DW-156, DW-157 oraz DW-59 i DW-89; plany 7.33–7.39. Zmiany względem przebiegu 1: P0 (ekran wprost na HDMI, port 9224, zgody), zimny restart przed S5, S3 (kryterium z `loginGap`, DW-156 na poziomie problemu), S4 (karta z postępem), S10, S16 (DW-148), S28 i nowe S43, S44.
- Wpisy logu (przebieg 2): `A inventory --version-contains ecc30f9` nie ma przebiegów; `git diff --stat 3ffc0ca HEAD -- src web` pokazuje tylko `web/page/drivers/netflix/check-recorder.test.ts`, więc kod produktu jest ten sam co w buildzie `3ffc0ca`, najnowszym z logami w `recent_versions` (5 przebiegów kontroli D-pada 7.39, 2026-11-08). Wszystkie SPEC-i wiersza poniżej zostały sprawdzone na jego inventory (`action`, `appLaunch`, `appStateChanged`, `backResolved`, `foregroundChanged`, `pageActionDelivered`, `pageBackResult`, `pageHello`, `pageMedia`, `pagePauseDelivered`, `pagePlayback`, `pageScreen`, `pageTextFocus`, `pauseResolved`, `probeExisting`, `renewSession`, `snapshotPublished`, `start`, `stop`, `systemResumed`, `trustedKeyDispatched`, `trustedKeyRejected`, `windowCommand`). Wpisów z przebiegu 1 poniżej, których ten build nie pisał, dotyczy to samo zastrzeżenie.
- Wpisy logu (przebieg 1, zachowane): `A inventory --version-contains c9561da` (HEAD) nie ma przebiegów; `src/` i `web/` są bez zmian od `f2e8176` (`git diff --stat f2e8176 HEAD -- src web` puste), więc SPEC-i wzięto z inventory buildu `f2e8176`, najnowszego w `recent_versions` (m.in. `pageScreen.data.name`, `pageActionDelivered.data.key`, `trustedKeyDispatched.data.key` ∈ {Space, ArrowRight, ArrowLeft}, `backResolved.data.outcome` ∈ {handled, notHandled}, `pauseResolved.data.outcome=paused`, `systemResumed`, `renewSession`, `probeExisting`). Z logów starszych buildów tej epiki, tym samym kodem, ale nie z `f2e8176`: `pagePlayback` (pola `title`, `seriesId`, `state`), `pageMedia` (`height`, `keySystem`), `adoptionProbed` (`result`, `action`), `appAdopted`, `closeResolved.data.outcome=ready`, `pagePrepareCloseDelivered`, `pageCloseReady`, `pageReloaded.data.trigger`. Niezweryfikowane na żywym logu, z kodu: `prepareClose`, `closeReady`; występują tylko w Uwagach.

**Poza zakresem odbioru (pokrywają testy, retro i S1–S4):** rozpoznanie ekranów i reguła Back na fixture'ach (Done when 1, Vitest); kształt faktu `playback` i jednostki AD-7 (R6, Vitest i S2); transport bez `Runtime.enable`, stare `id`, odrzucenie akcji w przerwie CDP (R10, testy .NET, strażnik literału); `textFocus` aplikacji nieaktywnej i styl `input-active` (R13, testy; reszta w epic-osk); PageRuntime każdego kafelka `web` i jedno `ProcessExited` w harnessie (R17, testy); wynik pomiaru wielogodzinnego w zminimalizowanym oknie (R12, Done when 4, wpis 24: 240 i 252 min). Wpisy 7.34–7.39 (krok 14, odzyskiwanie ringu, port, bramka scalenia, test DW-149, krok 17) pokrywają testy i ich własne przebiegi; w odbiorze wraca z nich tylko S3 jako bramka regresji i obserwacje S10, S16.

## Przygotowanie (P0)

Legenda: `A` = `uv run .claude/skills/fp-acceptance/scripts/acceptance.py`, `LOGS` = `--logs "%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl"`, `PS` = `powershell -NoProfile -ExecutionPolicy Bypass -File`, `FORBID` = `--forbid-level warn,error --allow "msg=appIconMissing"` (brak ikon daje celowy `warn`), `EXE` = `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`.

| # | Krok | Oczekiwane |
|---|------|------------|
| P0.1 | Polecenie identyfikacji z AGENTS.md; `git rev-parse --short HEAD`; `git status --porcelain -- src web tools` | UM760 (MEDIASTATION, F7BSI, EliteMini Series); brak zmian; skrócony HEAD wpisany w miejsce `HEADSHA` w asercji S5 |
| P0.2 | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | exit 0; `EXE` świeży |
| P0.3 | `PS tools/check-dpad-verdict.ps1`, `PS tools/check-watch-keys-prompt.ps1`, `PS tools/check-dpad-title-steps.ps1`, `PS tools/check-dpad-login-step.ps1`, `PS tools/check-checks-module.ps1`, `PS tools/check-run-entries.ps1`, `PS tools/check-home-s10.ps1 -SelfTest`, `PS tools/check-netflix-preflight.ps1 -SelfTest` | wszystkie exit 0 |
| P0.4 | Żaden proces `MediaStation` nie działa; `apps.json` UM760 (`%LOCALAPPDATA%\MediaStation\config\apps.json`) ma kafelek `netflix` z `cdpPort` 9224 (7.36; sprawdzone przy przygotowaniu planu 2026-11-08: 9224) i port 9224 jest wolny (`Get-NetTCPConnection -LocalPort 9224`); Nimbalyst na 9222 może zostać; brak zaplanowanego `MediaStation-PauseMeasure` (`Get-ScheduledTask`); żadna inna sesja agenta nie obciąża procesora w czasie S1–S4 (S3 mierzy czas, A28/P8 retro) | czyste środowisko; nikt inny nie używa konta Netflix (plan ma 2 ekrany) |
| P0.5 | Pilot G20S Pro z dongle USB; **ekran (TV albo monitor) podłączony wprost do HDMI UM760**, bez huba USB-C i bez przejściówki DP→HDMI (obejście 7.33 / bugu 23, DW-59, DW-145); ustalić i zapisać w dowodzie: ekran (model), port UM760, czy w drodze jest hub, przejściówka lub dłuższy kabel, tryb (rozdzielczość, częstotliwość, głębia z ustawień Windows, jeśli dostępne); pomocniczo `Get-CimInstance -Namespace root\wmi WmiMonitorConnectionParams` (`VideoOutputTechnology`: 5 = HDMI) jako sprawdzenie, nie dowód; Netflix zalogowany w `profiles\netflix`; ustalić, czy konto ma serial z czołówką (do S16) i krótki serial z ostatnim odcinkiem (do części 9) | połączenie zapisane w dowodzie P0 (S6, S38, S43, S44 dotyczą tego ekranu); gdy ekran stoi na hubie, odbiór idzie dalej, a objaw jest znanym wynikiem 7.33 (hub), nie otwarciem 7.33 na nowo |
| P0.6 | `A say "test głosu" --voice "pl-PL"`; ustalić kanał rozmowy podczas pokazu (kiosk zakrywa ekran) | system mówi po polsku; w razie potrzeby `A overlay start` |
| P0.7 | Zgody i przygotowanie konta; pytam użytkownika wprost i zapisuję odpowiedzi w dowodzie: (a) czy puścić S16 z próbą DW-148 (pauza w czołówce i klik pominięcia przesuwają prawdziwe konto); (b) czy puścić S35 (`limit`, potrzebne dwa inne strumienie konta); (c) czy użytkownik obejrzy około 2 minut odcinka serialu (na dowolnym urządzeniu) przed S4, żeby w rzędzie „Oglądaj dalej” była karta serialu z postępem dla `netflix-playback`; (d) czy zostawić S40–S41 (pauza ≥ 2 h) | odpowiedzi zapisane; brak zgody na (a) lub (b) daje „nie dotyczy” z powodem w S16 lub S35, a brak (c) „nie dotyczy” w S4 dla `netflix-playback` |

## Scenariusze

Wspólne: okno logu każdego wiersza zaczyna się od `A mark` tuż przed czynnością (`<mark>`), chyba że wiersz wskazuje inaczej. Wiersze `user-hardware` używają `A wait --since <mark> --for ... --say "<zaproszenie>" --voice "pl-PL" --beep --countdown 3 --timeout 60 LOGS` (wyjątki: S26 `--timeout 600`, S40 bez `--countdown` i z `--timeout 3600` po zgłoszeniu powrotu przez użytkownika) i potem `A check --since <mark> --until <until> ... FORBID LOGS`. Skróty: `E "..."` = `--expect "..."`; `HOME` = `E "msg=action,data.kind=home:1" E "msg=windowCommand,data.type=ShowShell,data.result=completed:1" E "msg=foregroundChanged,data.owner=shell:>=1"`; `NF` = `data.appId=netflix`. Kontrole S1–S4 startują własne kopie aplikacji i wymagają, by produkt nie działał.

| # | Scenariusz | Actor | Oczekiwane | Assertion | Kind | Done when |
|---|------------|-------|------------|-----------|------|-----------|
| S1 | `--smoke netflix` po 7.32 na świeżym publishu (A12 (3)) | agent | start, `hello`, profil albo `profileGate: skipped`, ≥ 1080p bez błędu DRM, pauza, Back; key system w raporcie | `PS tools/check-smoke.ps1 -Publish`, exit 0; raport z `profileGate` i key systemem zapisany w dowodzie | pass/fail | 2 |
| S2 | Kontrola pauzy po 7.32 (A12 (3)) | agent | wszystkie kroki, `browseTitleRan: true` | `PS tools/check-netflix-pause.ps1`, exit 0 | pass/fail | 3 |
| S3 | Kontrola D-pada na końcowym kodzie jako bramka regresji R2 i R5, częstość DW-126 i DW-129 (A12 (5), A23 (4)) | agent | trzy kolejne przebiegi dopuszczalne (patrz Assertion); kroki 1–17 bez wyłączeń (`$ExcludedSteps` puste, krok 17 liczony); S3 biegnie bez innej sesji obciążającej procesor | `PS tools/check-netflix-dpad.ps1` do trzech kolejnych przebiegów dopuszczalnych, najwyżej pięć przebiegów łącznie. Przebieg jest dopuszczalny, gdy: exit 0; albo exit 2 wyłącznie z `noGate`, `promptGaps` lub `loginGap` i bez problemów (decyzja epiki 2026-11-05, DW-157); albo exit 1, którego jedynym problemem w `VERDICT` jest `[14] watch-keys-paused-left` (znany DW-156, decyzja Orchestratora 2026-11-08 (auto)): taki przebieg jest zapisany jako „znany, DW-156”, nie przerywa serii i nie liczy się do trzech. Każdy inny problem, także inny z kroku 14, to porażka S3 (regresja R5). Krok 14 „nie dotyczy” z powodem nie jest porażką (DW-147). W dowodzie każdego przebiegu: kod wyjścia, `login-path` z `summary.results.loginPath` (`error`, `profiles-then-error`, `gap` albo `other`; `profiles-then-error` i `gap` byłyby pierwszym żywym dowodem tych dróg), liczba `keydown` w 13a i pola z fokusem w 11, folder dowodów, oraz co biegło obok | pass/fail with measurement | 5 (mechanizm) |
| S4 | Po jednym żywym przebiegu kontroli ze scalonymi regułami (DW-142, A12 (4)) | agent | każda kontrola exit 0; `netflix-playback` z kartą serialu z postępem w „Oglądaj dalej” (P0.7 (c)) | kolejno `PS tools/check-<n>.ps1` dla `browserhost-errors`, `browserhost-reconnect` (`-CdpPort 9224`), `browserhost-reload`, `browserhost-restart`, `browserhost-e2e`, `moonlight-return`, `foreground-report`, `netflix-playback`, `netflix-screens`; każdy exit 0 (`netflix-pause` liczy S2); `moonlight-return` bez `-MoonlightHost` ma „nie dotyczy” (host ALDER nie bierze udziału w odbiorze); `netflix-playback` z exit 2 przy braku karty serialu ma „nie dotyczy” z powodem, nie porażkę | pass/fail | DW-142 |
| S5 | Świeży build produktu startuje po zimnym restarcie systemu, ekran główny gotowy | agent | po S1–S4 użytkownik robi zimny restart UM760 (Start → Uruchom ponownie); po starcie: wersja z HEAD, BrowserHost włączony, Netflix nie działa, żaden `msedge` jeszcze nie ruszał (pierwszy Edge po zimnym starcie przypada na S6) | w dowodzie: `(Get-CimInstance Win32_OperatingSystem).LastBootUpTime` przed `A launch` i `Get-Process msedge` puste; `A launch --exe EXE --ready "msg=snapshotPublished" LOGS`, `A focus --pid <pid>`; `A check --since <mark> E "msg=start,data.version~=HEADSHA:1" E "msg=browserHostEnabled:1" E "msg=probeExisting,data.appId=netflix,data.outcome=notRunning:1" FORBID LOGS`; `A foreground --pid <pid>` zgodny | pass/fail | start |
| S6 | OK na kafelku otwiera Netflixa (pierwszy start po zimnym starcie, ekran wprost na HDMI; sprawdzenie obejścia 7.33) i strona zgłasza ekran | user-hardware | start, `hello` z `webdriver=false`, pierwszy ekran `profiles` (bramka) albo `browse`; log bez `error` i `warn` | `A wait --for "msg=pageScreen,data.appId=netflix" ...`; `A check E "msg=appLaunch,data.appId=netflix:1" E "msg=pageHello,data.appId=netflix,data.webdriver=false:>=1" E "msg=pageScreen,data.appId=netflix:>=1" --ordered` | pass/fail | 5, R1 |
| S44 | Obraz po starcie Netflixa po zimnym starcie nie gaśnie i nie szumi (obejście 7.33, bug 23, DW-59, DW-145) | observation | przez pierwszą minutę po OK na kafelku (w tym na bramce profilu, jeśli się pokaże) obraz stoi bez zgaśnięcia, szumu i migania; wystąpienie objawu przy ekranie wprost na HDMI otwiera 7.33 na nowo (DW-145), przy hubie to znany wynik 7.33; użytkownik podaje, czy objaw wystąpił, i ewentualnie od którego momentu | werdykt użytkownika; do wyniku dołączony fragment logu S6 i połączenie ekranu z P0.5 | observation | 5, DW-59 |
| S7 | Ramka na ostatnio używanym profilu, nic nie wybiera się samo | observation | jeśli bramka: ramka na ostatnim profilu, po 10 s bez naciśnięcia nadal bramka; bez bramki: „nie dotyczy” | werdykt użytkownika | observation | R3, 5 |
| S8 | OK na profilu wchodzi na stronę główną; DW-89 | user-hardware | z bramką: `profiles` → `browse` po jednym OK; bez bramki zapis „bramka nie pojawiła się po starcie” jako wynik DW-89 | `A wait --for "msg=pageScreen,data.appId=netflix,data.name=browse" ...`; `A check --since "row:S6" --plan <plan> E "msg=pageScreen,data.appId=netflix,data.name=browse:>=1"`; obecność `data.name=profiles` przed `browse` zapisana w dowodzie | pass/fail with measurement | R3, R11, 5 |
| S9 | Strzałki i OK docierają do strony wyłącznie jako akcje | user-hardware | akcje strzałek i OK dostarczone stronie, w tym trzymana strzałka; ekran `modal` po OK na karcie; `search` w nagłówku | `A wait --for "msg=pageScreen,data.appId=netflix,data.name=search" --timeout 180 ...`; `A check E "msg=pageActionDelivered,data.appId=netflix,data.key=right:>=5" E "msg=pageActionDelivered,data.appId=netflix,data.key=down:>=1" E "msg=pageScreen,data.appId=netflix,data.name=modal:>=1" E "msg=pageScreen,data.appId=netflix,data.name=search:>=1" E "msg=pageTextFocus,data.appId=netflix,data.active=true:>=1" E "msg=trustedKeyRejected:0"` | pass/fail | R2, 5 |
| S10 | Ramka widoczna, rząd „Oglądaj dalej” i rząd kołowy, modal trzyma ramkę, kursor ukryty; ramka po przerysowaniu strony (N6, DW-154, DW-151, A23 (6)) | observation | jedna ramka `focus-ring-injected` zawsze na ekranie, także przy trzymanej strzałce i na krótkim lub kołowym rzędzie; gdy Netflix przerysuje rząd, ramka nie znika na dłużej i nie przeskakuje do innego rzędu (produkt tego nie loguje, więc to obserwacja); z modalu nie wychodzi; brak kursora; pole wyszukiwania aktywne dopiero po OK (późny autofokus Netflixa na świeżym `/search` i jego zdjęcie pierwszą strzałką to znane zachowanie, AD-6, epic-osk R1, nie porażka) | werdykt użytkownika | observation | R2, 5 |
| S11 | Back zamyka okno tytułu | user-hardware | `modal` → Back obsłużony → `browse` | `A wait --for "msg=backResolved,data.appId=netflix,data.outcome=handled" ...`; `A check E "msg=pageBackResult,data.appId=netflix,data.handled=true:>=1" E "msg=backResolved,data.appId=netflix,data.outcome=handled:>=1" E "msg=pageScreen,data.appId=netflix,data.name=browse:>=1" E "msg=windowCommand,data.type=ShowShell:0"` | pass/fail | R4, 5 |
| S12 | Back na stronie głównej Netflixa wraca na ekran główny, potem OK na kafelku wraca | user-hardware | `notHandled`, ekran główny; po OK Netflix na wierzchu | `A wait --for "msg=foregroundChanged,data.owner=app,data.appId=netflix" --timeout 90 ...`; `A check E "msg=backResolved,data.appId=netflix,data.outcome=notHandled:1" E "msg=windowCommand,data.type=ShowShell,data.result=completed:1" E "msg=foregroundChanged,data.owner=shell:>=1" E "msg=foregroundChanged,data.owner=app,data.appId=netflix:>=1" E "msg=appLaunch:0" --ordered` | pass/fail | R4, 5 |
| S13 | Odcinek startuje D-padem: ekran `watch`, obraz ≥ 1080p | user-hardware | `watch`, fakt `playback` w stanie `playing` (trasa D-padem, DW-135), `pageMedia` z wysokością | `A wait --for "msg=pageScreen,data.appId=netflix,data.name=watch" --timeout 120 ...`, potem 30 s; `A check E "msg=pageScreen,data.appId=netflix,data.name=watch:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1" E "msg=pageMedia,data.appId=netflix:>=1"`; `data.height` i `data.keySystem` z `pageMedia` oraz `title`, `seriesId` z `pagePlayback` zapisane w dowodzie | pass/fail with measurement | R6, R11, 5 |
| S14 | Trasa D-padem do `/watch` niesie tytuł (DW-135, A12 (2)) | agent | fakt `playback` z `title` serialu po wejściu z modalu | `A check --since "row:S13" --plan <plan> E "msg=pagePlayback,data.appId=netflix,data.kind=episode:>=1"`; pusty wynik = DW-135 trafia na trasę D-pada, zapis do Sofii o osobny wpis | pass/fail | R6, R14 |
| S15 | OK pauzuje i wznawia, strzałki przewijają | user-hardware | dwa OK jako `Space`, prawo i lewo jako zaufane klawisze, stan `paused` i znów `playing` | `A wait --for "msg=trustedKeyDispatched,data.appId=netflix,data.key=ArrowLeft" --timeout 90 ...`; `A check E "msg=trustedKeyDispatched,data.appId=netflix,data.key=Space:>=2" E "msg=trustedKeyDispatched,data.appId=netflix,data.key=ArrowRight:>=1" E "msg=trustedKeyDispatched,data.appId=netflix,data.key=ArrowLeft:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=paused:>=1" E "msg=trustedKeyRejected:0"` | pass/fail | R5, 5 |
| S16 | „Pomiń czołówkę” dostaje OK (DW-95, DW-97); pauza w czołówce, klik pominięcia i strzałki (DW-148, A23 (5)) | observation | gdy przycisk jest widoczny: OK go aktywuje, odcinek się nie pauzuje; za zgodą z P0.7 (a): pauza w czołówce, OK na przycisku pominięcia, potem trzymana strzałka w prawo przewija; brak przewinięcia to wpis dla Sofii (DW-148 zostaje otwarty z tym dowodem), nie koniec odbioru; bez przycisku na koncie albo bez zgody „nie dotyczy” z powodem | werdykt użytkownika; dołączone `trustedKeyDispatched` strzałek i `pagePlayback` z `A check --since <mark>` | observation | R5 |
| S17 | Obraz i dźwięk, brak ramki na odtwarzaczu (DW-131) | observation | ostry obraz, dźwięk; przez cały wieczór żadnej ramki na odtwarzaczu poza ekranem przerywającym; OK zawsze pauzuje | werdykt użytkownika (do końca pokazu; zmiana zapisywana w Uwagach) | observation | R18, 5 |
| S18 | Home na `/watch`: jedna akcja, jedna pauza, jedno `ShowShell` (DW-51) | user-hardware | Home, pauza potwierdzona przed ekranem głównym | `A wait --for "msg=action,data.kind=home" ...`; `A check HOME E "msg=pagePauseDelivered,data.appId=netflix:1" E "msg=pauseResolved,data.appId=netflix,data.outcome=paused:1" --ordered`; `A foreground --pid <pid>` zgodny | pass/fail | R7, 3 |
| S19 | Kafelek „W tle · <tytuł>, wstrzymane”; dźwięk ucichł od razu | observation | linia z tytułem serialu z S13 | werdykt użytkownika | observation | R14 |
| S20 | Powrót zastaje pauzę, OK wznawia | user-hardware | Netflix na wierzchu, OK jako akcja, stan `playing` | `A wait --for "msg=pagePlayback,data.appId=netflix,data.state=playing" --timeout 90 ...`; `A check E "msg=foregroundChanged,data.owner=app,data.appId=netflix:>=1" E "msg=pageActionDelivered,data.appId=netflix,data.key=ok:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1" E "msg=appLaunch:0" --ordered` | pass/fail | R7, 3 |
| S21 | Odcinek stał w tym samym miejscu i gra dalej | observation | brak przeskoku i ponownego ładowania | werdykt użytkownika | observation | 3 |
| S22 | Alt+Tab z grającego odcinka zatrzymuje go, powrót i OK wznawia (DW-103) | user-hardware | przełączenie z zewnątrz → pauza; powrót, OK, `playing` | `A wait --for "msg=pagePlayback,data.appId=netflix,data.state=playing" --timeout 120 ...`; `A check E "msg=foregroundChanged,data.owner=foreign:>=1" E "msg=pauseResolved,data.appId=netflix,data.outcome=paused:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1" --ordered` | pass/fail | R7, R16, 3 |
| S23 | Po Alt+Tab odcinek był zatrzymany (obraz i dźwięk) | observation | cisza po przełączeniu | werdykt użytkownika | observation | R7 |
| S24 | Back na odcinku, Home na stronie głównej (DW-118, DW-136) | user-hardware | Back obsłużony na `watch`, potem `browse`, potem Home | `A wait --for "msg=action,data.kind=home" --timeout 90 ...`; `A check E "msg=backResolved,data.appId=netflix,data.outcome=handled:>=1" E "msg=pageScreen,data.appId=netflix,data.name=browse:>=1" HOME --ordered` | pass/fail | R4, R14 |
| S25 | Kafelek bez tytułu i bez „wstrzymane” po wyjściu z odcinka (A12 (2)) | observation | linia bez tytułu; tytuł nie wraca po kilku sekundach | werdykt użytkownika | observation | R14 |
| S26 | Prawdziwe uśpienie z odcinkiem w tle i wybudzenie pilotem | user-hardware | Home → pauza, wybudzenie, odnowienie sesji, bez nowego startu | `A wait --for "msg=renewSession,data.appId=netflix" --timeout 600 ...`; `A check E "msg=pauseResolved,data.appId=netflix,data.outcome=paused:>=1" E "msg=systemResumed:>=1" E "msg=renewSession,data.appId=netflix:>=1" E "msg=appLaunch:0" --ordered` | pass/fail | R7, R3 |
| S27 | Po wybudzeniu OK na kafelku i OK wznawia odcinek | user-hardware | Netflix na wierzchu, `playing` | `A wait --for "msg=pagePlayback,data.appId=netflix,data.state=playing" --timeout 120 ...`; `A check E "msg=foregroundChanged,data.owner=app,data.appId=netflix:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1" E "msg=appLaunch:0"` | pass/fail | 3 |
| S28 | Po wybudzeniu obraz wraca sam (obejście 7.33), ten sam Netflix, odcinek w tym samym miejscu | observation | ekran wprost na HDMI nie zostaje ciemny po wybudzeniu pilotem (ciemny ekran, który wraca dopiero po odłączeniu i podłączeniu kabla, otwiera 7.33 na nowo, DW-145); bez nowego okna i bez profilu do wyboru (jeśli bramka: ramka na profilu, nic samo) | werdykt użytkownika | observation | R3, 3, DW-59 |
| S43 | Decyzja produktowa DW-144: czy ekran użytkownika musi zostać na hubie USB-C | observation | użytkownik odpowiada: ekran zostaje wprost na HDMI (Sofia zamyka DW-144 jako niepotrzebny) albo musi zostać na hubie (Sofia robi z zwalniania chronionego wyjścia Edge po `systemResumed` story); odpowiedź zapisana wprost | decyzja użytkownika (nie porażka żadnego wiersza) | observation | DW-144 |
| S29 | Awaria MediaStation przy grającym `/watch`, Home w przerwie, restart (AD-10, 7.32) | agent | `Stop-Process -Id <pid> -Force` przy `playing`; użytkownik wciska Home na zaproszenie; `A launch --exe EXE --ready "msg=snapshotPublished" LOGS`, `A focus --pid <pid>`; adopcja i pytanie strony | `A check --since <mark> E "msg=probeExisting,data.appId=netflix,data.outcome=adopted:1" E "msg=appAdopted,data.appId=netflix:1" E "msg=adoptionProbed,data.appId=netflix:1" E "msg=appLaunch:0" FORBID LOGS`; `data.result` i `data.action` z `adoptionProbed` zapisane w dowodzie | pass/fail with measurement | R15, R7 |
| S30 | Po adopcji pilot działa i odcinek wznawia się OK | user-hardware | OK na kafelku, strzałki dostarczone, `playing` | `A wait --for "msg=pagePlayback,data.appId=netflix,data.state=playing" --timeout 120 ...`; `A check E "msg=foregroundChanged,data.owner=app,data.appId=netflix:>=1" E "msg=pageActionDelivered,data.appId=netflix:>=2" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1"` | pass/fail | R15, 3 |
| S31 | Po restarcie kafelek prowadzi do tego samego okna, odcinek stał na pauzie | observation | jedno okno, bez ładowania od nowa (albo jeden cichy reload, jeśli S29 dał `reload`), pauza do OK | werdykt użytkownika | observation | R15, 3 |
| S32 | Reload przy adopcji tylko po `noRuntime`; dźwięk po reloadzie w tle (DW-70) | agent | `pageReloaded` z `trigger=adoption` wtedy i tylko wtedy, gdy S29 zapisał `result=noRuntime` | `A check --since "row:S29" --plan <plan> E "msg=pageReloaded,data.appId=netflix,data.trigger=adoption:<0 albo 1 wg S29>" FORBID LOGS` (liczbę wpisuje sesja z dowodu S29 przed uruchomieniem) | pass/fail | R15 |
| S33 | Ekran po ostatnim odcinku: ramka na głównym przycisku, OK go aktywuje (DW-130, DW-132, DW-133) | observation | ramka na głównej akcji, strzałki po przyciskach, OK aktywuje; bez takiego serialu „nie dotyczy” | werdykt użytkownika | observation | R18, 5 |
| S34 | „Czy nadal oglądasz?”, gdy się pojawi (DW-130, DW-134) | observation | jak S33; po zniknięciu nakładki OK pauzuje; nie wystąpił w pokazie = „nie dotyczy” | werdykt użytkownika | observation | R18, 5 |
| S35 | Prawdziwy ekran `limit` (DW-86), opcjonalny, tylko za wyraźną zgodą użytkownika (P0.7 (b)) | user-hardware | przy dwóch innych strumieniach konta: `pageScreen limit` z `root=true`, ramka na głównej akcji; bez dwóch urządzeń albo bez zgody „nie dotyczy” | `A wait --for "msg=pageScreen,data.appId=netflix,data.name=limit" --timeout 300 ...`; `A check E "msg=pageScreen,data.appId=netflix,data.name=limit,data.root=true:>=1"`; ekran `error` zamiast `limit` zapisany jako wynik DW-86 | pass/fail | R1, R3 |
| S36 | Zamknięcie z menu kafelka po `/watch`: przejście na `/browse` i `closeReady` | user-hardware | Home, menu kafelka, „Zamknij”; `prepareClose` doręczone, odpowiedź `ready`, proces kończy się | `A wait --for "msg=appStateChanged,data.appId=netflix,data.to=notRunning" --timeout 120 ...`; `A check E "msg=pagePrepareCloseDelivered,data.appId=netflix:1" E "msg=closeResolved,data.appId=netflix,data.outcome=ready:1" E "msg=appStateChanged,data.appId=netflix,data.to=notRunning:1" --ordered` | pass/fail | R9 |
| S37 | Przy zamknięciu nie słychać podglądu `/browse`; ekran planu wolny od razu (DW-105, DW-106) | observation | cisza przy zamknięciu; od razu potem Netflix na drugim urządzeniu nie pokazuje limitu (jeśli użytkownik chce sprawdzić) | werdykt użytkownika | observation | R9 |
| S38 | Start Netflixa na TV bez czarnego ekranu i szumu (DW-59, bug 23); sprawdzenie obejścia 7.33 | observation | OK na kafelku: obraz bez czarnej klatki i szumu; częstotliwość i głębia z ustawień Windows zapisane, jeśli dostępne; połączenie ekranu z P0.5 w wyniku; wystąpienie objawu przy połączeniu wprost otwiera 7.33 na nowo (DW-145), przy hubie to znany wynik 7.33; monitor zamiast TV: ta sama obserwacja, DW-59 zapisuje, że ekranem był monitor | werdykt użytkownika | observation | 5 |
| S39 | TV wyłączony na 10 s i włączony: kiosk zakrywa ekran, Home wraca (DW-40) | user-hardware | po włączeniu TV Home → ekran główny | `A wait --for "msg=action,data.kind=home" --timeout 180 ...`; `A check HOME`; obserwację zakrycia ekranu po włączeniu TV użytkownik podaje w wyniku, a monitor zamiast TV daje „nie dotyczy” dla tej części | pass/fail | 5 |
| S40 | Pauza ≥ 2 h w środku odcinka przy wyłączonym TV, opcjonalna (DW-123, DW-73) | user-hardware | Home w środku odcinka, TV wyłączony, po powrocie OK, OK, `playing`, bez `error` | `A mark` przed Home; po zgłoszeniu powrotu `A wait --for "msg=pagePlayback,data.appId=netflix,data.state=playing" --timeout 3600 ...`; `A check E "msg=pauseResolved,data.appId=netflix,data.outcome=paused:>=1" E "msg=pagePlayback,data.appId=netflix,data.state=error:0" E "msg=pagePlayback,data.appId=netflix,data.state=playing:>=1" --ordered`; czas pauzy z `--since`/`--until` zapisany | pass/fail with measurement | R12, 3 |
| S41 | Po długiej pauzie odcinek gra kilka minut bez błędu | observation | brak ekranu błędu, obraz i dźwięk przez ≥ 3 min | werdykt użytkownika | observation | R12 |
| S42 | Czyste zamknięcie i cały przebieg bez ukrytych błędów | agent | `A close --pid <pid>`, `stop` z `exitCode 0`; od S5 zero błędów poza celowymi | `A check --since "row:S5" --plan <plan> E "msg=stop,data.exitCode=0:>=1" E "msg=pageMessageRejected:0" E "msg=trustedKeyRejected:0" E "msg=commandFailed:0" E "msg=orchestratorFailed:0" E "msg=browserCommandFailed:0" --forbid-level warn,error --allow "msg=appIconMissing" --allow "msg=cdpLost" --allow "msg=backTimeout" LOGS` (`cdpLost` z S29, `backTimeout` dopuszczony tylko przy uśpieniu i adopcji; każde wystąpienie wyjaśnione w dowodzie) | pass/fail | całość |

Dlaczego każdy scenariusz:

- **S1**: R11 i Done when 2 nie mają żywego przebiegu po 7.32 (P5 retro). Bez niego jedyna szybka kontrola maszyny przed wydaniem byłaby niesprawdzona na końcowym kodzie.
- **S2**: kontrola pauzy była ostatnio zielona przed 7.32, który zmienił BrowserHost. Sprawdza obietnicę „wyjście zatrzymuje, OK wznawia” na końcowym kodzie.
- **S3**: kod wyjścia kontroli D-pada jest bramką regresji całej nawigacji (R2) i OK/strzałek na `/watch` (R5); daje częstość rzadkich zakłóceń DW-126, DW-129 i DW-156, a `login-path` pierwszy żywy dowód dróg kroku 17. Wykluczenie tylko problemu `watch-keys-paused-left` (nie całego kroku 14) zostawia R5 pod kontrolą, a jednego znanego zakłócenia nie robi porażką. Bez S3 nie wiadomo, czy 7.34–7.39 trzymają się na końcowym kodzie.
- **S4**: 7.30 scalił reguły dziewięciu kontroli bez żywego przebiegu; bez tego ich kod 0 w przyszłych ticketach nic nie znaczy.
- **S5**: odbiór dotyczy końcowego buildu; nieświeży publish przechodziłby niezauważony. Zimny restart przed nim odtwarza warunek, w którym wystąpił bug 23.
- **S6–S8**: R3 i decyzja o `profileGate` (do potwierdzenia przy odbiorze); S8 daje też odpowiedź na DW-89, czy bramka wraca po wieczorze.
- **S44**: obejście 7.33 w warunku, w którym objaw wystąpił (pierwszy start Edge po zimnym starcie). Jeśli ekran wprost na HDMI zgaśnie, wyjaśnienie z hubem jest niepełne i 7.33 wraca (DW-145); bez tego Done when 5 na TV nie ma podstawy.
- **S9–S10**: R2, sedno epiki: fokus tylko przez akcje, widoczny, w modalu, na rzędzie kołowym z `followTwin` (N6), którego nie widziały soczewki przeglądu.
- **S11–S12**: R4, Back jak na TV; porażka zostawia Elizę bez wyjścia z Netflixa pilotem.
- **S13–S14**: obraz ≥ 1080p na prawdziwym pilocie i odpowiedź na N2: czy trasa D-padem gubi tytuł (DW-135). Porażka S14 daje osobny wpis, nie blokadę.
- **S15–S17**: R5 i R18 w zwykłym oglądaniu; S16 zawiera próbę DW-148 (klik pominięcia przy pauzie, potem strzałki), którą kontrola D-pada celowo omija (DW-147); S17 pilnuje DW-131, którego fałszywy pozytyw zamieniłby OK z pauzy w klik.
- **S18–S21**: Done when 3 i DW-51; bez tego wyjście w trakcie odcinka gubi miejsce albo daje podwójne Home.
- **S22–S23**: R7 i R16 dla przełączenia z zewnątrz, którego kontrole nie robią fizycznie (DW-103).
- **S24–S25**: R14 i DW-118, DW-136; kafelek nie może mówić „wstrzymane”, gdy nic nie jest wstrzymane.
- **S26–S28**: R7 przy prawdziwym uśpieniu (Modern Standby), dotąd tylko syntetycznym; S28 sprawdza też obejście 7.33 po wybudzeniu (ekran nie zostaje ciemny przy HDMI wprost).
- **S43**: DW-144 czeka na decyzję użytkownika o ekranie; od niej zależy, czy wybudzenie przez hub trzeba naprawiać w produkcie (story), czy projekt zakłada ekran wprost na HDMI.
- **S29–S32**: R15 i AD-10 „Adopcja” z 7.32, zbudowane bez żywej awarii przy grającym Netfliksie; porażka zostawia martwego pilota przy zdrowo wyglądającym kafelku.
- **S33–S35**: R18 i R1 dla ekranów, których bez nadzoru nie da się wywołać; reguła nakładki opiera się na niezmierzonym DOM (N5).
- **S36–S37**: R9 i DW-105, DW-106; zamknięcie z `/watch` nie może trzymać ekranu planu ani grać podglądu.
- **S38–S39**: Done when 5 na TV i DW-40, DW-59; objaw w S38 wskazuje bug 23, nie tę epikę.
- **S40–S41**: DW-123, pauza w środku odcinka przy wygaszonym ekranie, której pomiar runnera nie objął.
- **S42**: ukryte błędy całego wieczoru; bez tego odbiór widziałby tylko to, o co pytał.

## Uwagi

- **Kontrole S1–S4 a pokaz.** Każda kontrola trzyma jeden ekran planu i startuje własną kopię aplikacji. Uruchamiać po kolei, przed S5, przy zamkniętym produkcie; Netflix na drugim urządzeniu w tym czasie zmienia wynik (`limit`). Kontrola, która zatrzyma się na `limit`, ma „nie dotyczy” z tym powodem, nie porażkę.
- **Ekran i bug 23.** Odbiór stoi na obejściu 7.33: ekran wprost na HDMI UM760 (P0.5). Objaw (zgaśnięcie z szumem, ciemny ekran po wybudzeniu) przy połączeniu wprost otwiera 7.33 na nowo (DW-145); przy hubie jest znanym wynikiem 7.33, nie porażką epiki. Objaw wskazuje S44 (start), S38 (TV) i S28 (wybudzenie); wiersze `agent` i `user-hardware` ich nie oceniają. Jeśli ekran zgaśnie, zapisać `displayState`, jeśli host je zgłosi (nie widziano w logu przebiegu 1), i czas od OK.
- **Bramka profilu.** Jeśli w S6 pojawi się bramka, a w S3 jej nie było, wynik S8 opisuje to wprost (DW-89). DW-87 (inne profile, np. dziecięcy): użytkownik może po S8 wejść raz innym profilem; `pageScreen` z `data.name=error` na zdrowej stronie to wynik DW-87, zapisany w dowodzie S8.
- **Prawdziwy błąd odtwarzacza (DW-104).** Nie da się go wywołać. Jeśli w czasie pokazu wystąpi, zapisać `pagePlayback,data.state=error` i `pageReloaded`, sprawdzić ze słuchu dźwięk po reloadzie i Back z przeładowanego odcinka; dopisać jako wiersz poza tabelą w Uwagach z dowodem.
- **S29.** Notes epiki mówią o restarcie „przez `--supervise`”, ale tego trybu w kodzie nie ma (`ExitCode.cs:4`: „przyszłego `--supervise`”; należy do epic-deploy-resilience). Restart robi więc agent zwykłym `A launch`, tak jak nadzorca by to zrobił; sprawdzana jest adopcja, nie nadzorca (decyzja 2026-11-06 (auto)). `cdpLost` w przerwie jest celowy.
- **S35.** Wymaga dwóch innych strumieni na koncie (plan ma 2 ekrany). Nie uruchamiać bez zgody użytkownika na użycie konta na innych urządzeniach.
- **S40.** Można zostawić na noc po S39; `A mark` przed Home, a S41 rano. Pomiar runnera (`pause-measure.ps1`) pozostaje niezainstalowany (DW-143).
- **Niezweryfikowane na żywym logu:** `prepareClose` i `closeReady` (z kodu); asercje używają `pagePrepareCloseDelivered` i `closeResolved`, widzianych w logach tej epiki.
- **Kanał rozmowy.** Kiosk zakrywa ekran; zaproszenia idą głosem (`--say`), a gdy użytkownik chce czytać, `A overlay start`.
- **Zimny restart przed S5 (przebieg 2).** Po S4 użytkownik restartuje UM760; sesja odbioru wznawia się od `A next <plan>` (tak wznowiono przebieg 1 po restarcie po S8). `LastBootUpTime` i brak procesu `msedge` idą do dowodu S5. S1–S4 uruchamiają Edge przed restartem i nie psują tego warunku.
- **S3 i obciążenie (P8, A28).** Przed S3 i w jego trakcie żadna inna sesja agenta nie robi `dotnet test` ani nie obciąża procesora; dowód każdego przebiegu zapisuje, co biegło obok. Jedyne wystąpienie DW-156 na obecnym kodzie wypadło właśnie przy takim obciążeniu (retro v4, S4). Jeśli `watch-keys-paused-left` wystąpi mimo ciszy, to materiał do Sofii (A29), a nie powód do przerwania odbioru.
- **S3, graniczne przypadki.** Przebieg z kodem 1 i dwoma problemami `[14]`, z których jeden to `watch-keys-paused-left`, jest porażką. Przebieg z `loginGap` w kroku 17 (kod 2 bez problemów) jest dopuszczalny, ale krok nie sprawdził ringu logowania; `login-path` stoi w dowodzie, a przy trwale wracającej bramce każdy przebieg da `gap`. Pięć przebiegów bez trzech dopuszczalnych to porażka S3 z listą problemów każdego.
- **DW-148 w S16.** Próba przesuwa prawdziwe konto, więc idzie tylko za zgodą z P0.7 (a); odcinek trzeba zatrzymać w czołówce, a po kliku pominięcia przytrzymać strzałkę w prawo. Wynik bez przewinięcia nie blokuje epiki: Sofia dostaje wpis i dowód (S4 retro v4, DW-148).
- **Decyzje `(auto)` do potwierdzenia przez użytkownika** (zbiór z `git grep -n "(auto)"` po folderze epiki, Notes epiki, pliku inicjatywy i architekturze oraz z A23 (9) retro v4). Użytkownik może którąkolwiek odrzucić przy odbiorze; odrzucenie wraca do Sofii:
  - metryka po tytule w krokach 5–6 kontroli D-pada (Sofia, 2026-11-07, wpis 35);
  - OK po odzyskaniu ringu bez kliku (7.35, 2026-11-08);
  - usunięcie okna pola w kontroli (Review 7.35, 2026-11-08);
  - port Netflixa 9224 zamiast 9222 (Sofia, 2026-11-07, wpis 36; decyzja użytkownika 2026-11-06 o wolnym porcie, wybór numeru automatyczny);
  - merge 7.34 przy niestabilnym teście DW-149 oraz wykluczenie kroku 17 w 7.35 (Build lead; krok 17 jest teraz liczony);
  - S4 `netflix-playback` i S7 bez wpisów w sprawie stanu konta (Sofia, 2026-11-07);
  - wpisy 37–39 przed odbiorem i połączenie A20 z A21 (Sofia, 2026-11-08);
  - lista zaślepek samotestów w jednym pliku zamiast znacznika (7.37, 2026-11-08);
  - test DW-149 sprawdza `error` przed potwierdzeniem startu (7.38, 2026-11-08);
  - w kroku 17 inny ekran to problem bez przerwania, `isTrusted` zostaje licznikiem (7.39, 2026-11-08);
  - „3 kolejne przebiegi” z 7.39 jako przebiegi 3–5 (7.39, 2026-11-08);
  - DW-156 bez wpisu przed odbiorem (Orchestrator, 2026-11-08) i jego wykluczenie w S3 na poziomie problemu `watch-keys-paused-left`, nie kroku 14 i nie przez `$ExcludedSteps` (ta decyzja planu, 2026-11-08 (auto), z zalecenia retro v4, S4);
  - `profileGate` (2026-11-05, potwierdzona po retro A4) i bramka PO z wpisu 3 przeniesiona na granicę epiki (2026-10-30);
  - Notes epiki 2026-11-07 (auto): przeniesienie bugu 23 do epiki jako wpis 33, wynik 7.33 (przyczyna poza MediaStation, 6 prób zamiast ≥ 15 + ≥ 15, przypisanie hubowi jako korelacja bez kontroli A-B-A, DW-145), DW-59 zostaje otwarty, zmiana aktywacji z bugu 18 zostaje;
  - Decyzje tego planu (2026-11-08 (auto)): S3 kończy się po trzech dopuszczalnych przebiegach, najwyżej pięciu, a przebieg z samym DW-156 się nie liczy; zimny restart przed S5; nowe wiersze S43 i S44; S35, S16 (DW-148) i S40–S41 tylko za zgodą z P0.7.

## Kryterium odbioru

Muszą przejść: S1–S3, S5, S6, S8, S9, S11–S13, S15, S18, S20, S22, S24, S26, S27, S29, S30, S32, S36, S42. Razem dają R2–R5, R7, R9, R11, R15 i Done when 2, 3 oraz mechanizm Done when 5. S3 przechodzi, gdy są trzy kolejne przebiegi dopuszczalne według jego Assertion (kod 0; kod 2 wyłącznie z `noGate`, `promptGaps` lub `loginGap`; przebieg z samym `[14] watch-keys-paused-left` jest znany, DW-156, i się nie liczy), a każdy inny problem kroku 14 jest porażką.

Mogą się różnić z wyjaśnieniem, a decyzję podejmuje użytkownik:

- S4: kontrola z sprzętem niedostępnym (Moonlight) ma „nie dotyczy”, a `netflix-playback` bez karty serialu z postępem też; porażka innej trafia do rejestru jako regresja scalenia 7.30 i do `bmad-build`, bo to narzędzia, nie produkt.
- S14: brak tytułu na trasie D-pada to DW-135; Sofia dostaje osobny wpis, epika może być przyjęta z nim jako znanym brakiem.
- S35, S39 (część TV), S40: zależne od konta, ekranu i czasu; „nie dotyczy” z powodem nie jest porażką. Porażka S35 lub S40 to wada R1 lub R12 do rejestru albo do `bmad-architecture` (polityka pauzy w Core).
- S8 bez bramki: to wynik DW-89, nie porażka; potwierdza albo podważa decyzję o `profileGate`.

S7, S10, S16, S17, S19, S21, S23, S25, S28, S31, S33, S34, S37, S38, S41, S43 i S44 są obserwacjami: werdykt należy do użytkownika. Zgaśnięcie ekranu w S44, S38 lub S28 przy ekranie wprost na HDMI otwiera 7.33 na nowo (DW-145), a przy hubie jest znanym wynikiem 7.33; S43 jest decyzją produktową (DW-144), nie porażką. Decyzją, a nie porażką, jest też potwierdzenie przez użytkownika decyzji `(auto)` z Notes (lista w Uwagach: m.in. `profileGate`, bramka PO wpisu 3, port 9224, wpisy 37–39, wykluczenie DW-156 w S3).

„Zaakceptowana” oznacza dla projektu, że Netflix działa cały wieczór samym pilotem, tak jak obiecuje CAP-8, a epic-osk i epic-do-oceny mogą budować na tym driverze i jego faktach. Status epiki zmienia tylko Sofia (`bmad-agent-po`) po słowie „accepted” od użytkownika.

## Wyniki: przebieg 1 (2026-11-06/07, przerwany po S8 bez werdyktu użytkownika; historia, nie bramka)

Sesja 2026-11-06, HEAD `310310c`, build `1.0.0+310310c10fa52cd872f1f3c22d41d0fb2c672cf7`, UM760 (host MEDIASTATION, F7BSI, EliteMini Series). Ekran: monitor Dell (nie TV). Kanał: nakładka z napisami i głos pl-PL. Konto: serial 1670, profil Filip. S35 za zgodą użytkownika; S40–S41 pominięte decyzją użytkownika.

| # | Wynik | Dowód |
|---|-------|-------|
| P0 | pass (2026-11-06, HEAD 310310c), z odstępstwem: kafelek `netflix` przeniesiony na `cdpPort` 9224 | P0.1 UM760, `git status --porcelain` puste. P0.2 `dotnet publish` exit 0, EXE 23:04:54, wersja `1.0.0+310310c…`. P0.3: check-dpad-verdict, check-checks-module, check-run-entries, check-home-s10 -SelfTest, check-netflix-preflight -SelfTest: wszystkie exit 0. P0.4: brak procesu MediaStation, brak `MediaStation-PauseMeasure`; port 9222 trzyma Nimbalyst (klient agenta), więc za zgodą użytkownika `apps.json` kafelka `netflix` zmieniono 9222 → 9224 (kopia `config\apps.json.pre-acceptance-9222`); 9224, 9235, 9236 wolne. Potrzebny ticket: domyślny port Netflixa poza 9222 (decyzja użytkownika 2026-11-06). P0.5: monitor Dell, serial 1670, profil Filip. P0.6: głos pl-PL i nakładka działają |
| S1 | fail (2026-11-06, HEAD 310310c) przebieg 1: ActivateWindow ForegroundDenied; przebieg 2 zielony; bramka profilu w przebiegu 1, pominięta w 2; w tym czasie działały nakładka odbioru i Nimbalyst | exit 1; run log C:\Users\UYTKOW~1\AppData\Local\Temp\acc-s1.log<br>`VERDICT FAIL (2 problems)`<br>`- live run 1: no completed windowCommand ActivateWindow after the browser start`<br>`- live run 1: log warn: windowCommand {"type":"ActivateWindow","cmdId":3,"hwnd":24774808,"result":"ForegroundDenied"}`<br>dowody: %LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261106-220815 |
| S1 (rerun 1) | pass (2026-11-06, HEAD 310310c) powtórzenie na prośbę użytkownika, który podczas pierwszego przebiegu klikał w inne okno | exit 0; run log C:\Users\UYTKOW~1\AppData\Local\Temp\acc-s1b.log<br>`22:11:27.351 live run 2: pass`<br>`22:11:27.402 profile gate shown in: ; skipped in: live run 1, live run 2`<br>`VERDICT PASS: --smoke rejects bad arguments before the mutex, respects a live instance, and 2 runs in a row pass the profile gate or its skip, play >= 1080p, pause, back out to browse, close the browser and exit 0 (without the profile gate…` |
| S2 | pass (2026-11-06, HEAD 310310c) | exit 0; run log C:\Users\UYTKOW~1\AppData\Local\Temp\acc-s2.log<br>`VERDICT PASS: Home stopped the episode before mute and minimize, it stood for 5 s after the return from the tile, OK resumed it with video.play() and no key, a hung page held neither the shell nor, past the deadline, the rest of the leave,…` |
| S3 | fail (2026-11-06, HEAD 310310c) 13 problemów, wszystkie w kroku 14 (watch-keys): pierwsze OK na /watch bez Space i bez pauzy, następne nie odwróciły stanu; log: %TEMP%\acc-s3.log | exit 1; run log C:\Users\UYTKOW~1\AppData\Local\Temp\acc-s3.log<br>`- [14] watch-keys-resume: paused is not false within 3 s of OK`<br>`- [14] watch-keys-resume: keydown went from 2 to 3, expected no key: OK on a paused video is video.play()`<br>`- [14] watch-keys-resume: t stands at 101.793634` |
| S3 (rerun 1) | fail (2026-11-06, HEAD 310310c) powtórzenie na prośbę użytkownika: 17 problemów, inne niż za 1. razem: ramka na rzędzie (right-3..left-8), pole wyszukiwania z fokusem bez klawisza, pauza i przewijanie na /watch (krok 14); log: %TEMP%\acc-s3b.log | exit 1; run log C:\Users\UYTKOW~1\AppData\Local\Temp\acc-s3b.log<br>`VERDICT FAIL (17 problems)`<br>`- [11] fresh-search: the field has focus 3 s after the first pageScreen, without a key`<br>`- [14] watch-keys-resume: paused is not false within 3 s of OK` |
| S4 | pass z wyłączeniami (2026-11-06, HEAD 310310c): 7 z 9 exit 0; moonlight-return nie dotyczy (wymaga -MoonlightHost, host ALDER nie bierze udziału w odbiorze); netflix-playback nie dotyczy (exit 2: na koncie brak karty serialu z postępem i miejscem do grania) | exit 0: browserhost-errors, browserhost-reconnect (-CdpPort 9224), browserhost-reload, browserhost-restart, browserhost-e2e, foreground-report ('5 starts, 5 raises and 4 Alt+Tab switches'), netflix-screens ('expected pageScreen sequence on the real page'); logi %TEMP%\acc-s4-*.log |
| S5 | fail (2026-11-06, HEAD 310310c) foreground zgodny (pid 11224) | window since 2026-11-06T22:37:48.874Z until 2026-11-06T22:37:56.524Z; `msg=start,data.version~=310310c:1` want 1, got 0; `msg=browserHostEnabled:1` want 1, got 1; `msg=probeExisting,data.appId=netflix,data.outcome=notRunning:1` want 1, got 1; forbid error,warn: 0 (allowed: msg=appIconMissing, 3)<br>`{"ts":"2026-11-06T22:37:49.420Z","level":"info","src":"app","msg":"browserHostEnabled","data":{"apps":2}}` |
| S5 (rerun 1) | pass (2026-11-06, HEAD 73a5ef2) HEAD zmienił się w trakcie: równoległy commit 73a5ef2 (tylko .agents/skills/delegate, git diff 310310c..73a5ef2 -- src web tools puste); S3/S4 przebudowały publish z 73a5ef2; foreground zgodny (pid 11224) | window since 2026-11-06T22:37:48.874Z until 2026-11-06T22:37:56.524Z; `msg=start,data.version~=73a5ef2:1` want 1, got 1; `msg=browserHostEnabled:1` want 1, got 1; `msg=probeExisting,data.appId=netflix,data.outcome=notRunning:1` want 1, got 1; forbid error,warn: 0 (allowed: msg=appIconMissing, 3)<br>`{"ts":"2026-11-06T22:37:49.021Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0+73a5ef2770552872e587749c318b356c94cf3bae","pid":11224,"args":[]}}` |
| S6 | pass (2026-11-06, HEAD 73a5ef2) pierwszy ekran browse, bramka profilu się nie pojawiła | window since 2026-11-06T22:40:09.620Z until 2026-11-06T22:40:28.211Z; `msg=appLaunch,data.appId=netflix:1` want 1, got 1; `msg=pageHello,data.appId=netflix,data.webdriver=false:>=1` want >=1, got 1; `msg=pageScreen,data.appId=netflix:>=1` want >=1, got 1; order ok<br>`{"ts":"2026-11-06T22:40:22.487Z","level":"info","src":"browser","msg":"appLaunch","data":{"appId":"netflix","commandLine":"\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe\" --user-data-dir=C:\\Users\\Użytkownik\\AppData…` |
| S7 | nie dotyczy (2026-11-06, HEAD 73a5ef2): Netflix pominął wybór profilu, pierwszy ekran browse | S6: pageScreen name=browse 22:40:24.991Z, brak name=profiles |
| S8 | pass (2026-11-06, HEAD 73a5ef2) DW-89: bramka nie pojawiła się po starcie, brak name=profiles przed browse; w S1 bramka wystąpiła w 1 z 4 przebiegów smoke | window since 2026-11-06T22:40:09.620Z until 2026-11-06T22:40:30.000Z; `msg=pageScreen,data.appId=netflix,data.name=browse:>=1` want >=1, got 1<br>`{"ts":"2026-11-06T22:40:24.991Z","level":"info","src":"browser","msg":"pageScreen","data":{"appId":"netflix","name":"browse","root":true}}` |
| S9 | | |
| S10 | | |
| S11 | | |
| S12 | | |
| S13 | | |
| S14 | | |
| S15 | | |
| S16 | | |
| S17 | | |
| S18 | | |
| S19 | | |
| S20 | | |
| S21 | | |
| S22 | | |
| S23 | | |
| S24 | | |
| S25 | | |
| S26 | | |
| S27 | | |
| S28 | | |
| S29 | | |
| S30 | | |
| S31 | | |
| S32 | | |
| S33 | | |
| S34 | | |
| S35 | | |
| S36 | | |
| S37 | | |
| S38 | | |
| S39 | | |
| S40 | | |
| S41 | | |
| S42 | | |

Przerwa 2026-11-06/07: użytkownik zrestartował UM760 po S8; wznowienie od S9 na tym samym buildzie 73a5ef2, środowisko sprawdzone ponownie (brak MediaStation, 9224 wolny, apps.json z 9224).

2026-11-07, HEAD 695bcdc (build 73a5ef2), UM760: przy starcie S9 objaw bugu 23 (backlog, DW-59). Słowa użytkownika: "Po odpaleniu Netflixa na chwilę pojawił się ekran wyboru profilu, a potem ekran zgasł, pokazywał szum, potem znowu gasł i ostatecznie pozostał wygaszony"; obraz wrócił dopiero po odłączeniu i ponownym podłączeniu monitora (Dell, DP), aplikację zamknięto 2x Alt+F4 na ślepo. Według użytkownika objaw wystąpił też 2026-11-06 w pierwszej części odbioru, ale wtedy ustąpił sam. Log (pid 5412): appLaunch 09:59:07Z, pageScreen profiles 09:59:10Z, akcje right/left/right 09:59:21-23Z, cdpClosed 09:59:38Z, stop exitCode 0 09:59:55Z; zero warn/error poza appIconMissing, brak zdarzeń displayState. Windows (System, Application, Kernel-PnP) nie zapisał w tym czasie żadnych zdarzeń. Tryb 3840x2160@60, 32 bpp, AMD Radeon 760M, sterownik 32.0.32015.7029, Edge 156.0.4314.58 --kiosk. Różnice względem 2026-11-06: pierwszy start Edge po zimnym starcie systemu, pokazana bramka profilu; 2026-11-06 przed pokazem było ok. 40 min kontroli z wieloma startami Edge. Wynik S38 wpisuje się po decyzji użytkownika; S9 nie ruszyło.

Przerwanie 2026-11-07 (UM760, build 73a5ef2): decyzja użytkownika po objawie bugu 23 przy S9. Nie uruchomiono S9-S42 (S7 nie dotyczy, S1-S6 i S8 wypełnione): bez obrazu pokaz nie jest możliwy. Odbiór wraca po rozwiązaniu bugu 23, nowym przebiegiem (`new-pass`). Uwaga 2026-11-06: według użytkownika wcześniejsze wystąpienie było "podczas pokazu, na pierwszym kroku" (S6, appLaunch 22:40:22Z), ekran wrócił sam. Kafelek `netflix` w `apps.json` UM760 zostaje na `cdpPort` 9224 (kopia z 9222 w `config\apps.json.pre-acceptance-9222`).

## Wyniki: przebieg 2 (nowy odbiór, plan przygotowany 2026-11-08, base_head ecc30f9)

Przebieg 2 po przerwaniu przebiegu 1 (bug 23 przy S9, 2026-11-07). Pusta tabela; sesja odbioru wpisuje HEAD, build, ekran i połączenie (P0.5), zgody (P0.7) i datę przed pierwszym wierszem. Wyniki przebiegu 1 stoją wyżej jako historia.

| # | Wynik | Dowód |
|---|---|---|
| P0 |  |  |
| S1 |  |  |
| S2 |  |  |
| S3 |  |  |
| S4 |  |  |
| S5 |  |  |
| S6 |  |  |
| S44 |  |  |
| S7 |  |  |
| S8 |  |  |
| S9 |  |  |
| S10 |  |  |
| S11 |  |  |
| S12 |  |  |
| S13 |  |  |
| S14 |  |  |
| S15 |  |  |
| S16 |  |  |
| S17 |  |  |
| S18 |  |  |
| S19 |  |  |
| S20 |  |  |
| S21 |  |  |
| S22 |  |  |
| S23 |  |  |
| S24 |  |  |
| S25 |  |  |
| S26 |  |  |
| S27 |  |  |
| S28 |  |  |
| S43 |  |  |
| S29 |  |  |
| S30 |  |  |
| S31 |  |  |
| S32 |  |  |
| S33 |  |  |
| S34 |  |  |
| S35 |  |  |
| S36 |  |  |
| S37 |  |  |
| S38 |  |  |
| S39 |  |  |
| S40 |  |  |
| S41 |  |  |
| S42 |  |  |
