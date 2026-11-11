---
type: epic
title: "Stabilizacja Netflixa po odbiorze epiki 7"
parent: initiative-mediastation-mvp
covers: [CAP-8, CAP-5]
sources: [_bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md, _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, _bmad-output/initiative-mediastation-mvp/deferred-work.md]
companions: [_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md]
after: []
assignee: ""
risk: high
refined: true
---

# Stabilizacja Netflixa po odbiorze epiki 7

## Description

Epika napraw po odbiorze epic-netflix-dpad na UM760 (przebieg 2, HEAD `8a33bf6`, werdykt użytkownika „accepted”, zamknięcie „z otwartymi punktami”, 2026-11-09). Odbiór przeszedł z 7 oblanymi wierszami obowiązkowymi; te, które są usterkami produktu albo kontroli, wracają tu jako wpisy: smoke i kontrola pauzy czerwone na końcowym kodzie (S1, S2), adopcja po awarii zostawia kiosk na stronie nowej karty (S30, S31), ostrzeżenia w logu wieczoru (S42), brak `screen search` (S9), rozbieżność pozycji po wybudzeniu (S27), brak faktów na `/watch` z adresu (DW-135) i brak dojścia pilotem do kontrolek odtwarzacza (uwaga użytkownika przy S10 i S17). Wymagania CAP-8 i R1–R18 epiki 7 się nie zmieniają; ta epika przywraca je tam, gdzie odbiór pokazał lukę.

## Outcome

Eliza ma ten sam wieczór z Netflixem co w odbiorze epiki 7, ale bez znanych luk: kontrole regresji są zielone, awaria MediaStation nie zostawia przeglądarki na obcej stronie, a napisy i język dźwięku zmienia pilotem; sygnałem jest powtórzenie oblanych wierszy odbioru na UM760.

## Requirements

- R1 (spec CAP-8 success 2; AD-13; epic-netflix-dpad R11; odbiór S1, S2): `--smoke netflix` (`tools/check-smoke.ps1 -Publish`) i kontrola pauzy (`tools/check-netflix-pause.ps1`) przechodzą z kodem 0 na kodzie z `master` na bieżącej maszynie, a każda porażka nazywa ekran i krok, na którym stanęła.
- R2 (spec CAP-8; AD-10 „Adopcja”; epic-netflix-dpad R15; odbiór S29–S31; DW-160): Po adopcji kiosku, którego dokument nie jest stroną aplikacji (np. `edge://newtab`, `about:blank`), OK na kafelku nie prowadzi na stronę przeglądarki: aplikacja wraca na swoją stronę według reguły AD-10 albo kafelek przechodzi w `Failed` z restartem z menu.
- R3 (spec CAP-8 success 1; AD-7, AD-12; epic-netflix-dpad R6; DW-135; odbiór S27): Fakt `playback` idzie na każdym `/watch`, także załadowanym z adresu (reload, adopcja, bezpośredni link), a jego `position` odpowiada miejscu, które widać na ekranie, także po wybudzeniu.
- R4 (spec CAP-5, CAP-8; AD-5, AD-10; odbiór S42): Wieczór taki jak S5–S41 odbioru nie daje wpisów `warn` ani `error` poza dozwolonymi w planie odbioru; zniknięcie urządzenia audio w czasie reguły i restart aplikacji w `Failed` z menu kafelka mają wpis z nazwanym powodem na poziomie, który nie udaje awarii.
- R5 (spec CAP-8 success 1; AD-6, AD-7; epic-netflix-dpad R1; DW-84; odbiór S9): Wejście D-padem w wyniki wyszukiwania daje `screen{name:"search"}`, także gdy Netflix zmienia widok bez mutacji `childList`.
- R6 (spec CAP-8 intent, „D-pad wystarcza do każdej akcji”; EXPERIENCE Interaction Primitives, „W Netflixie”; uwaga użytkownika przy S10 i S17; DW-159): Na `watch` pilotem da się dojść do kontrolek odtwarzacza Netflixa, co najmniej napisów i języka dźwięku, i je zmienić, według mapowania klawiszy z EXPERIENCE; OK, lewo i prawo działają dalej jak w R5 epiki 7.

## Constraints

- Lista metod CDP z AD-1 jest zamknięta, a `Runtime.enable` jest zakazane w każdej ścieżce (AD-1).
- Driver rozmawia wyłącznie przez API PageRuntime; logika serwisu nie trafia do C# (AD-6).
- Repo jest publiczne: fixture'y DOM są minimalne i oczyszczone (Constraints epiki 7).
- Okno przeglądarki nigdy nie dostaje `SW_HIDE` (D7361-1254, S8).
- Każdy komunikat strony jest rekordem Core z wyeksportowanym schematem i wygenerowanymi typami TS (AD-16).
- Tylko jedna sesja naraz prowadzi żywą maszynę i prawdziwe konto Netflix (AGENTS.md, „Sessions”); żywe kontrole nie zmieniają konta ponad to, co robią dziś.

## Done when

1. `tools/check-smoke.ps1 -Publish` i `tools/check-netflix-pause.ps1` dają kod 0 w dwóch kolejnych przebiegach na końcowym kodzie, ran on UM760 albo na bieżącej maszynie z zapisanym powodem (R1).
2. Testy i żywa kontrola adopcji pokazują, że kiosk na dokumencie spoza aplikacji nie zostaje na stronie przeglądarki, a zwykła adopcja grającego `/watch` dalej wraca na pauzę (R2).
3. Vitest i żywy przebieg pokazują fakty `playback` na `/watch` z adresu i pozycję zgodną z `currentTime` po wybudzeniu (R3); `screen search` w wynikach wyszukiwania (R5).
4. Log wieczoru w powtórzonym odbiorze nie ma ostrzeżeń poza dozwolonymi (R4).
5. Odbiór na UM760 powtarza S1, S2, S9, S27, S29–S31 i S42 epiki 7 oraz nowy scenariusz kontrolek odtwarzacza (R6), a użytkownik go przyjmuje.

## Boundaries

`web/page/drivers/netflix` i `web/page/runtime` (rozpoznanie ekranu, fakty `playback`, kontrolki odtwarzacza), adopcja w BrowserHost, `Smoke/` i `--smoke netflix`, wpisy logu AudioRouter i zamknięcia, kontrole `tools/check-smoke.ps1` i `tools/check-netflix-pause.ps1`. Nie: OSK, `textFocus` i bramka `Keyboard` (epic-osk), `RatingPolicy` i karty do oceny (epic-do-oceny), osobne kody wyjścia smoke, `--supervise` i odporność shella (epic-deploy-resilience), nowe zachowanie Home przy martwym MediaStation (architektura, DW-160), plan odbioru i jego asercje (`fp-acceptance`, DW-158).

- Must not change: R1–R18 epiki 7, które odbiór pokazał jako zielone (S3–S8, S10–S17, S19–S23, S25–S28, S32, S36–S39, S44).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-5, CAP-8, Success signal
- epic — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md, Requirements R1, R5, R6, R11, R15; Notes 2026-11-09
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, wiersze S1, S2, S9, S10, S17, S27, S29–S31, S42 i słowa użytkownika pod tabelą
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1, AD-5, AD-6, AD-7, AD-10 („Adopcja” → „Dokument spoza aplikacji”, „Przerwa MediaStation”), AD-12, AD-13, AD-14, AD-16
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives („W Netflixie”, „Odtwarzacz Netflixa (`watch`)”, W1–W10; tabela Back), J1, J5; DESIGN.md `focus-ring-injected-inset`
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-84, DW-135, DW-137, DW-158, DW-159, DW-160 oraz wpisy sweepu w 10

## Notes

- Decision (2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad): nowa epika zamiast dołączenia do istniejącej. `epic-osk` ma własny zakres (CAP-9) i jest już pocięta na 11 wpisów; `epic-do-oceny` i `epic-deploy-resilience` nie są refinowane i mają inne zdolności. Otwarte punkty odbioru dotyczą CAP-8 (i CAP-5 w S42), więc jedna epika z jednym odbiorem.
- Decision (2026-11-09 (auto), Sofia): w kolejności budowy ta epika stoi przed `epic-osk`. Powód: `check-smoke` i `check-netflix-pause` to bramki regresji kodu strony i drivera, który `epic-osk` zmienia (`textFocus`, `osk`), a czerwone bramki zrobiłyby jej werdykty nieczytelne; adopcja to luka R15 w już dostarczonym kodzie. `epic-osk` nie dostaje `after` na tę epikę: epiki budują się po kolei, a żaden wpis `epic-osk` nie potrzebuje wyniku tych napraw do startu. Odwrotna kolejność (najpierw OSK) jest do odwrócenia przez użytkownika bez zmiany wpisów.
- Decision (2026-11-09 (auto), Sofia): tracer bullet to wpis 1: `--smoke netflix` przechodzi przez każdą warstwę, której ta epika dotyka (BrowserHost, PageRuntime, driver, Orchestrator, `Smoke/`), a jego zielony wynik jest warunkiem czytelności reszty. Tory: 1 → 2 (kontrole) i 1 → 4 → 5 → 8 → 9 (driver), 3 → 7 (BrowserHost, adopcja i restart z `Failed`), 6 osobno (AudioRouter); 10 sweep na końcu.
- Decision (2026-11-09 (auto), Sofia): 10 wpisów, wszystkie `hitl = false`; bez osobnej story e2e, bo przebieg całości daje powtórzony odbiór. Bez `plan_checkpoint` i `done_checkpoint` (budowa bez nadzoru).
- Decision (2026-11-09 (auto), Sofia): wpis 3 czeka na architekturę: reguła AD-10 „Adopcja” nie mówi, co zrobić z dokumentem spoza aplikacji, a wybór (powrót historią, nawigacja na adres startowy, `Failed`) zmienia AD-10 (DW-160, `owner: architecture`). Wpis 9 czeka na UX: EXPERIENCE nie ma mapowania klawiszy do kontrolek odtwarzacza, a decyzja epiki 7 z 2026-10-30 („góra i dół na `watch` nic nie robią”) zostaje do zmiany przez UX (DW-159, `owner: ux`). Orchestrator puszcza oba dokumenty przed budową tej epiki (`fp-orchestrator`, „Document follow-ups”).
- Decision (2026-11-09 (auto), Sofia, replan po `f6a4398` i `e4c38da`): oba dokumenty z poprzedniej decyzji są gotowe, więc 3 i 9 nie czekają już na nic poza swoimi `after`. Architektura (AD-10, „Adopcja” → „Dokument spoza aplikacji” i „Przerwa MediaStation”, DW-160) dała regułę: jedna `Page.navigate` na `startUrl`, brak `hello` → `Failed`, log `adoptionProbed {result: foreign}` i `pageNavigated {trigger: adoption}`, walidacja `matches` w `DriverManifest.Parse`, origin przy reconnekcie i Renew przed pierwszym `hello`; kryteria i verify wpisu 3 biorą ją wprost, a 7 dostał nową ścieżkę do `Failed` bez sesji. UX (EXPERIENCE, „Odtwarzacz Netflixa (`watch`)”, W1–W10, J5; DESIGN `focus-ring-injected-inset`, DW-159) dał mapowanie klawiszy; wpis 9 bierze W1–W10 wprost, a jego verify wymaga nowego fixture'u z otwartym panelem i pomiaru tła panelu dla wariantu inset. Wymagania R2 i R6 się nie zmieniają (oba już odsyłały do AD-10 i EXPERIENCE); kolejność, `after`, tracer i liczba wpisów bez zmian. Wpis 9 zostaje wpisem bez pliku (story buduje się z wpisu).
- Known risk (2026-11-09 (auto), Sofia, z Handoff EXPERIENCE): jeśli Netflix otwiera panel dźwięku i napisów albo przyjmuje wybór tylko z zaufanego wejścia (`isTrusted`), wpis 9 potrzebuje poprawki AD-1/AD-7; budowa kończy się wtedy `Status: blocked` z pomiarem, a decyzja idzie do architektury. To ryzyko, nie `unknown`: nie blokuje startu.
- Dla `fp-acceptance` (2026-11-09 (auto), Sofia): scenariusz kontrolek odtwarzacza z Done when 5 to journey J5 z EXPERIENCE („Napisy do oryginału”: ↓ panel, ↓ do polskich napisów, OK, Back, oglądanie dalej z napisami) z wyjątkami W6 (nakładka przy otwartym panelu) i W8 (Home przy otwartym panelu). Powtórzenie S29–S31 sprawdza regułę AD-10: po adopcji kiosku na stronie nowej karty OK na kafelku daje stronę startową Netflixa, a odcinek wraca przez „Kontynuuj oglądanie”.
- Assumption: S1 i S2 mają wspólną przyczynę (`lastScreen browse`, `browseTitleRan false`: obie kontrole stają na stronie głównej), np. zmianę DOM Netflixa po stronie `/browse`; dlatego 2 czeka na 1. Gdy 1 wykaże inną przyczynę, 2 diagnozuje swoją.
- Assumption: ostrzeżenia `audioSessionFailed` z COMException `0x88890004` (`AUDCLNT_E_DEVICE_INVALIDATED`) biorą się z sesji audio, której urządzenie zniknęło (monitor HDMI jako wyjście dźwięku przy uśpieniu lub zmianie trybu); wpis 6 to potwierdza albo obala.
- Deferred: odbiór tej epiki na UM760 sprawdza też obserwacje epiki 7, których nie da się wywołać bez nadzoru: prawdziwy ekran `limit` (DW-86), pozostałe profile i profil z PIN-em (DW-87, DW-88), ekrany przerywające na `watch` (DW-130–DW-134), TV zamiast monitora i jego wyłączenie (DW-40), o ile użytkownik ma je pod ręką; brak ich to „nie dotyczy”, nie porażka.
- Deferred: obserwacje kontroli D-pada z epiki 7, które wracają przy następnym wystąpieniu (DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156), mają `owner` tej epiki: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, czy objaw wrócił, i dopisują `Update` do wpisu rejestru.
- Assumption obalone (2026-11-09 (auto), Build lead, z planów 12.1 i 12.2): S1 i S2 nie miały wspólnej przyczyny. S1 to wyścig smoke z czasem odpowiedzi Netflixa na `/browse` (12.1), a `browseTitleRan false` w S2 dawał sam problem `restore` po seeku na klatkę kluczową (12.2).
- Dla `fp-acceptance` (2026-11-09 (auto), Build lead, z budów 12.1–12.5): (1) S1 z pokazaną bramką profilu (`profileGate: shown`): żaden przebieg budowy jej nie dostał. (2) S29–S31 na zalogowanym profilu `netflix` z pilotem (12.3 sprawdziło origin tylko na niezalogowanym profilu kontroli). (3) S27 powtórzone z zanotowaniem pozycji na ekranie przed OK (12.5: przewinięcie w pauzie z S27 miało nieznanego sprawcę). (4) Przejście do następnego odcinka w tym samym dokumencie (DW-171) i, gdy wystąpią, prawdziwy błąd odtwarzania, `limit` i koniec odcinka (DW-172, DW-100, DW-101): fakty `playback` idą dalej z metadanymi grającego odcinka. Brak okazji to „nie dotyczy”, nie porażka.
- Assumption częściowo obalone (2026-11-10 (auto), Build lead, z planu 12.6): ostrzeżenia `0x88890004` z S42 to utrata urządzenia sesji audio Edge, ale nie HDMI: o każdej z trzech pór Kernel-PnP zgłosił nagłe usunięcie huba USB Genesys `VID_05E3`, a `USB Audio Device` i `JBL Quantum Stream` przeszły w NOTPRESENT. Dla `fp-acceptance`: S42 na UM760 może pokazać znikający hub USB (sprzęt użytkownika), który od 12.6 daje `info audioSessionInvalidated`, nie `warn`.
- Known risk (2026-11-10 (auto), Build lead): na UM760 `SC_MONITORPOWER` off wprowadza system w Modern Standby (Kernel-Power 506), nie wyłącza samego ekranu; budowa 12.6 tak uśpiła maszynę dwa razy. Kolejne briefy i odbiór nie traktują go jako odwracalnego zdarzenia.
- Decision (2026-11-10 (auto), Build lead, z planu 12.8): R5 zamknięte dla wyników wyszukiwania bez zmiany kodu: w S9 `pageScreen search` padło po końcu okna logu (DW-158), a żywa kontrola D-pada daje `search` 163 ms po wpisaniu. Klauzula „także bez mutacji `childList`” i Vitest z Done when 3 dla R5 zostają bez pokrycia kodem (sam adres, klasa albo tekst bez mutacji, `error` → `limit`: DW-84). Dla `fp-acceptance`: okno logu S9 od wejścia w pole do wyników na ekranie; obserwacja `pageScreen` na prawdziwym `limit`, gdy wystąpi (DW-84, DW-86).
- Decision (2026-11-10 (auto), Build lead, z planu 12.9 i jego niezależnego przeglądu): Known risk `isTrusted` nie zachodzi dla otwarcia i zamknięcia panelu dźwięku i napisów (niezaufany `click()` otwiera panel, niezaufany `pointerleave` go zamyka; handlery Netflixa nie czytają `isTrusted`), więc AD-1 i AD-7 bez zmian w tej epice. Nowy cel `panel` i `ServiceDriver.onPause` rozszerzają listy w tekście AD-6/AD-7; zapis architektury idzie przez DW-176 (Winston przy zamknięciu epiki), nie przez tę budowę.
- Decision (2026-11-10 (auto), Sofia, z retro epiki, commit `09d06fc`; rekomendacja Orchestratora): remediacja przed odbiorem to cztery nowe wpisy, po jednym na pozycję N z „Action items → Remediacja przed odbiorem”: 11 (N1, AudioRouter, F2.1–F2.2), 12 (N2, ostrzeżenia w oknie adopcji, F2.3), 13 (N3, krok 9c2 kontroli pauzy, F2.4), 14 (N4, panel po nieudanym zamknięciu, F2.5 i F2.18). Wszystkie `type = bug`, `hitl = false`, z plikiem i `refined: true` (kryteria i verify z retro), bez `after`, bo nie dzielą plików, a 12.1–12.10 są done. Kolejność budowy: 12 (risk `high`, z niezależnym przeglądem przed scaleniem, lekcja A6), 14 (żywy D-pad), 11 i 13 (bez żywej maszyny). 13 nie robi żywego przebiegu pauzy (DW-166; daje go S2 odbioru), 11 nie robi żywej utraty urządzenia (daje ją S42). Bez nowego sweepu: 12.10 jest done, a porządki z budów 11–14 idą do rejestru. Lekcje procesu A1–A8 i porządki rejestru A4 (DW-137, odroczenia 12.8, frontmatter `deferred: []`, F2.7–F2.20) zostają na zamknięcie epiki.
- Dla `fp-acceptance` (2026-11-10 (auto), Build lead, z 12.9): J5 krok 3 (OK na pozycji panelu) to pierwszy żywy wybór niezaufanym kliknięciem (W4, DW-181); gdyby Netflix go odrzucił, potrzebna poprawka AD-1/AD-7. Do oceny także W8 przy otwartym panelu (Home, Alt+Tab), biała ramka Netflixa wokół panelu obok ringu przy „jeden fokus” (DW-177) i ↓ przy schowanych kontrolkach na tytule bez przycisku pominięcia (DW-178).
- Dla `fp-acceptance` (2026-11-11 (auto), Build lead, z remediacji 12.12 i 12.14): (1) S29–S31: zamknięcie, restart, klawisz, Home i Back w oknie czekania na `hello` po adopcji dają `info` z `reason: adoptionPending` (12.12); Back w tym oknie może jeszcze dać `warn backTimeout` (DW-192, otwarte). (2) W8/J5: Home przy otwartym panelu dźwięku i napisów, potem powrót — panel, którego Netflix nie zamknął, nie ma ringu, OK wznawia, Back działa jak poza panelem (12.14, decyzja (auto): bez terminu w DOM, jedna powtórka zdarzeń opuszczenia, `panelDismiss` 5000 ms widocznej strony); ścieżka sprawdzona tylko w Vitest.
