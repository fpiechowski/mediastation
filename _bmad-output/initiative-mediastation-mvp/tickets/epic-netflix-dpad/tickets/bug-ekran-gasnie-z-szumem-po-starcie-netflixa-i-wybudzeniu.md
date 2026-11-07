---
id: 33
type: bug
title: "Po starcie Netflixa albo wybudzeniu ekran kilka razy gaśnie i wraca z szumem"
parent: epic-netflix-dpad
covers: []
after: []
assignee: ""
refined: true
hitl: true
risk: high
severity: P1
---

# Po starcie Netflixa albo wybudzeniu ekran kilka razy gaśnie i wraca z szumem

## Description

Po uruchomieniu Netflixa przez kafelek albo po wybudzeniu UM760 ekran kilka razy gaśnie i wraca z szumem, a po chwili sam wraca do normy. To ten sam objaw co w bugu 18 z epic-windows-audio, zamkniętym zmianą aktywacji okna (`6a6504e`), której plan nie zawiera dowodu przyczyny. Eliza traci obraz w chwili, gdy zaczyna oglądać, i nie ma jak temu zaradzić pilotem. Od 2026-11-07 obraz po takim zaniku może też nie wrócić sam, aż do odłączenia i podłączenia monitora, a objaw zaczyna się już na ekranie profili, przed odtwarzaniem (Notes, nawrót). Do 2026-11-07 był to bug 23 backlogu; od tej daty jest wpisem 33 epic-netflix-dpad, bo blokuje jej kolejny odbiór.

## Reproduction

1. Na **UM760** (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`) uruchom świeży publish bez dev harnessu, ekran DELL P2415Q 3840x2160 po DisplayPort, profil `profiles\netflix` zalogowany.
2. Wciśnij OK na kafelku Netflix i patrz na ekran przez około minutę.
3. Uśpij komputer, gdy Netflix działa, i obudź go po kilkunastu sekundach.
4. Actual: w odbiorze epic-browserhost (2026-10-30, build `b041c5d`) ekran gasł i wracał z szumem kilka razy po pierwszym starcie (S4, `ActivateWindow completed` 13:22:13Z) i po wybudzeniu (notatka z S19, `systemResumed` 13:41:05Z). To około 2 razy na 6 otwarć i wybudzeń.
5. Actual, wariant zimny (odbiór epic-netflix-dpad, 2026-11-07, build `73a5ef2`): restart systemu, potem pierwsze OK na kafelku Netflix; ekran gaśnie już na ekranie profili, pokazuje szum, gaśnie znowu i nie wraca, aż użytkownik odłączy i podłączy monitor (Notes, nawrót).
6. Expected: obraz pozostaje stabilny przy każdym starcie i wybudzeniu.

## Cause Hypothesis

Przyczyna jest nieznana. Log MediaStation nie ma w tych chwilach `warn` ani `error`, a Windows nie zapisał zdarzeń wyświetlania. Niesprawdzona hipoteza to ponowne uzgadnianie HDCP przy PlayReady SL3000. Bug 18 zakładał konflikt aktywacji okna z paskiem zadań; ta zmiana nie usunęła objawu, ale nie jest wykluczone, że go ogranicza. Netflix w zwykłym Edge bez MediaStation, na tym samym profilu, przez około 2 minuty nie dał objawu, lecz przy tej częstości jedna próba niczego nie rozstrzyga.

## Acceptance Criteria

1. **Przyczyna jest rozstrzygnięta**
   **Given** seria co najmniej 15 startów i wybudzeń przez MediaStation oraz co najmniej 15 startów Netflixa w Edge bez MediaStation, na UM760
   **When** dla każdej próby zapisany jest wynik obserwacji obrazu i odpowiadający fragment logu
   **Then** plan wskazuje ścieżkę, która wywołuje objaw, albo zawiera dowód `Source conflict:`, że przyczyna leży poza MediaStation

2. **Objaw nie występuje po poprawce**
   **Given** przyczyna leży w MediaStation i poprawka jest zbudowana
   **When** użytkownik wykonuje co najmniej 15 startów i wybudzeń
   **Then** ekran ani razu nie gaśnie i nie pokazuje szumu

3. **Poprawka ma test**
   **Given** poprawka zmienia kod MediaStation
   **When** działają testy .NET
   **Then** test przypina zmienione zachowanie i oblewa na kodzie przed poprawką

4. **Przyczyna poza MediaStation**
   **Given** dowód z kryterium 1 wskazuje przyczynę poza MediaStation
   **When** ticket się kończy
   **Then** Notes zawierają dowód i obejście dla użytkownika, a kryteria 2 i 3 nie dotyczą

## References

- parent — `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md`, Done when 5, Notes (DW-59)
- acceptance — `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, Wyniki (notatki pod tabelą, przerwanie 2026-11-07)
- ticket — `_bmad-output/initiative-mediastation-mvp/tickets/epic-windows-audio/tickets/bug-uruchomienie-netflixa-przez-kafelek-wywoluje-cykliczne-zaniki-obrazu.md` i jego plan (bug 18, `6a6504e`)
- acceptance — `_bmad-output/initiative-mediastation-mvp/tickets/epic-browserhost/epic-browserhost-um760-acceptance.md`, S4, notatka z S19, obserwacje po S46
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-1 (`--kiosk`), AD-10 (wybudzenie)

## Notes

- Decision: bug 18 zostaje zamknięty, bo należy do zaakceptowanej epiki; nawrót objawu śledzi ten ticket (2026-10-30).
- Decision: użytkownik zaakceptował epic-browserhost, wiedząc o tym objawie (2026-10-30).
- Assumption: serie po 15 prób przy częstości około 1/3 dają szansę poniżej 1%, że objaw istnieje, a nie wystąpi ani razu; plan może zmienić tę liczbę, gdy częstość okaże się inna.
- Weryfikacja: automat nie widzi obrazu. Agent przygotowuje serię na bieżącej maszynie, a obserwacje zbiera PO z użytkownikiem przed `done`. Bez UM760 lub ekranu kryteria 1 i 2 oznacza się jako nie dotyczy z powodem.
- Nawrót 2026-11-07, odbiór epic-netflix-dpad na UM760 (build `73a5ef2`, plan `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, notatki pod tabelą wyników): 2026-11-06 przy pierwszym starcie z kafelka w pokazie (appLaunch 22:40:22Z) ekran zgasł z szumem i wrócił sam; 2026-11-07 przy pierwszym starcie po zimnym starcie systemu (appLaunch 09:59:07Z, pageScreen `profiles` 09:59:10Z) zgasł, pokazał szum, znowu zgasł i nie wrócił, aż użytkownik odłączył i podłączył monitor. Objaw zaczął się już na ekranie profili, przed odtwarzaniem. Log MediaStation bez warn/error i bez zdarzeń `displayState`; System, Application i Kernel-PnP bez zdarzeń. Tryb 3840x2160@60, 32 bpp, AMD Radeon 760M, sterownik 32.0.32015.7029, Edge 156.0.4314.58 `--kiosk`, `cdpPort` 9224. Trop: wystąpienia przy pierwszym starcie (zimny Edge/GPU), po 40 min kontroli z wieloma startami Edge 2026-11-06 objaw nie wystąpił.
- Decision (user, 2026-11-07): bug 23 ma być rozwiązany przed kolejnym odbiorem epic-netflix-dpad, który na nim stoi. Wyjątek od zasady AGENTS.md: dla tego ticketu `hitl` jest akceptowalny, bo bez użytkownika przy ekranie przyczyny nie da się namierzyć. Sesja ma wywoływać objaw z monitoringiem w tle (np. ślad WPR/ETW profilu GPU: dxgkrnl i sterownik AMD, próbkowanie trybu wyświetlania co 1 s, log GPU Edge `--enable-logging`), z seriami zimnych startów (po restarcie systemu) obok ciepłych.
- Decision (2026-11-07 (auto), Sofia): ticket przechodzi z backlogu do epic-netflix-dpad jako wpis 33 (dawny bug 23 backlogu, ręcznie, jak wpisy 2 i 3: `tickets.py move` przenosi tylko wpisy) i stoi pierwszy w kolejności remediacji po przerwanym odbiorze, bo odbiór `new-pass` na nim stoi. `hitl: true` to jedyny wyjątek od zasady AGENTS.md „wpisy `hitl = false`” w tej epice, z decyzji użytkownika powyżej; pozostałe wpisy remediacji mają `hitl = false`. Notatka „Weryfikacja” wyżej (obserwacje zbiera PO przed `done`, bez UM760 nie dotyczy) przestaje obowiązywać: sesja idzie na UM760 z użytkownikiem przy ekranie.
- Decision (2026-11-07 (auto), Sofia): plan sesji wywołującej objaw, na UM760, jedna sesja na żywej maszynie (AGENTS.md, Sessions):
  1. Agent przygotowuje bez użytkownika skrypt `tools/` (nie produkt), który w tle i do pliku poza worktree zbiera: ślad WPR/ETW profilu GPU (`wpr -start GPU -filemode`; dxgkrnl, sterownik AMD), próbkowanie trybu wyświetlania co 1 s (rozdzielczość, odświeżanie, głębia, HDR, stan monitora z WMI `WmiMonitorBasicDisplayParams`; `EnumDisplaySettings` nie podaje na UM760 częstotliwości ani głębi (DW-59), więc te pola z `QueryDisplayConfig` albo DXGI), log GPU Edge (`--enable-logging --v=1`, w tym `chrome://gpu` po starcie) oraz log MediaStation z `appLaunch`, `pageScreen` i `ActivateWindow`; każda próba dostaje znacznik czasu, numer i rodzaj (zimny po restarcie systemu, ciepły, wybudzenie, Edge bez MediaStation). Dodatkowe flagi Edge dla logu GPU idą wyłącznie przez parametr skryptu albo kopię kafelka, nie przez zmianę `BrowserLaunch` w produkcie przed rozstrzygnięciem przyczyny.
  2. Użytkownik przy ekranie zgłasza każdy zanik (głosem albo klawiszem znacznika, wzór `A wait` z fp-acceptance) i mówi, czy obraz wrócił sam; agent zapisuje wynik każdej próby z fragmentem śladu ±10 s.
  3. Serie: co najmniej 5 zimnych startów (restart systemu, potem pierwszy start Netflixa z kafelka) obok co najmniej 10 ciepłych i 5 wybudzeń, oraz seria Edge bez MediaStation na tym samym profilu z `--kiosk` i bez niego; liczby z kryterium 1 obowiązują łącznie, a plan może je zmienić według częstości (Assumption wyżej). Zimne starty idą pierwsze, bo trop z 2026-11-07 wskazuje na pierwszy start po zimnym starcie.
  4. Po zaniku bez powrotu użytkownik odłącza i podłącza monitor, a agent zapisuje, co ślad pokazuje w tej chwili (reset trybu, utrata HPD, TDR).
  5. Ścieżka dalej według kryteriów 1–4: poprawka w MediaStation z testem albo `Source conflict:` z obejściem. Kryterium 2 sprawdza użytkownik w tej samej albo kolejnej sesji `hitl`.
- Decision (2026-11-07 (auto), Sofia): DW-59 w kolejnym odbiorze odsyła do tego wpisu (7.33), nie do backlogu.
- Check beyond the criteria (risk high, 2026-11-07 (auto), Sofia): w kolejnym odbiorze na UM760 S6 (pierwszy start z kafelka po zimnym starcie) i S38 (prawdziwe wybudzenie) przechodzą bez zaniku obrazu.
- Decision (user, 2026-11-07, plan 7.33, Decisions): kryterium 1 zamiast ≥ 15 startów i wybudzeń przez MediaStation i ≥ 15 startów Edge bez MediaStation: rozbiór na warianty A (pełny MediaStation) i B–D (sam Edge, Edge z aktywacją okna, Edge z CDP i skryptem strony), potem po próbach 1 i 2 (objaw 2/2, w A i w B) seria skrócona do 6 prób: 1 A zimny, 2 B zimny, 3 A ciepły, 4 A wybudzenie (przez hub), 5 A zimny i 6 A wybudzenie (ekran wprost na HDMI UM760). C i D odpadły, bo objaw wystąpił już w B. Assumption z 2026-10-30 o seriach po 15 przestaje obowiązywać.
- Correction (2026-11-07 (auto), Sofia): Reproduction krok 1 mówi „ekran DELL P2415Q po DisplayPort”; naprawdę monitor szedł kablem HDMI do huba USB-C, a hub do portu USB-C UM760 (DP Alt Mode: Windows widzi wyjście DisplayPort, `ConnectorType=10`, a na HDMI zamienia konwerter w hubie). Zapis „po DisplayPort” nie był sprawdzony (użytkownik, po próbie 4 planu 7.33).
- Source conflict (2026-11-07 (auto), Sofia, wynik 7.33; plan, „Wynik” i „Tabela prób”): przyczyna leży poza MediaStation, ścieżka kryterium 4; kryteria 2 i 3 nie dotyczą. Dowód, ran on UM760: zanik zaczyna się, gdy CDM PlayReady w Edge pierwszy raz od rozruchu włącza HDCP (`OPMSetProtectionLevel`, DxgKrnl w śladzie WPR): próba 1 (A) 0,46 s, próba 2 (B, sam Edge bez MediaStation, ta sama linia poleceń) 1,27 s przed znacznikiem zaniku; VSync ciągły, bez zmiany trybu, bez TDR, a MediaStation w tym oknie nie wykonuje operacji okna ani trybu. Ciepły start z HDCP już uwierzytelnionym (próba 3) bez objawu. Po wybudzeniu przez hub (próba 4) HDCP spada do 0 i wraca po 9 s, po ponownym podłączeniu monitora 3 × nieudane `OPMSetProtectionLevel` (`Status=-1`), a ekran zostaje ciemny, dopóki Edge żąda HDCP; obraz wraca dopiero po zamknięciu Edge i ponownym podłączeniu. Ekran wprost na HDMI UM760: zimny start (próba 5) i wybudzenie (próba 6) bez objawu, HDCP po wybudzeniu uwierzytelnia się ponownie w ok. 3,4 s bez nieudanych prób. Wskazana przyczyna: uwierzytelnianie HDCP przez konwerter DP→HDMI w hubie USB-C. Ślady: `%LOCALAPPDATA%\MediaStation\bug23\` na UM760 (ETL ok. 14 GB, poza repo, do ręcznego usunięcia, gdy nie będą potrzebne); narzędzie `tools/bug23-monitor.ps1`.
- Obejście dla użytkownika (2026-11-07, plan 7.33): monitor albo TV podłączyć wprost do portu HDMI UM760 (albo do DisplayPort bez konwertera), nie przez hub USB-C z wyjściem HDMI. Gdy przy połączeniu przez hub obraz zgaśnie i nie wraca: zamknąć Netflixa (Home albo Alt+F4), potem odłączyć i podłączyć kabel ekranu.
- Ograniczenia dowodu (niezależny przegląd 7.33, plan, Auto Run Result; 2026-11-07 (auto), Sofia): przypisanie hubowi wynika z korelacji z jedną zmianą połączenia (hub 4 próby, w tym 3 z objawem; HDMI wprost 2 bez objawu), bez kontroli A-B-A (powrotu na hub), bez innego huba lub kabla; to wskazanie, nie dowód wykluczający. Wniosek „poza MediaStation” jest mocniejszy, bo próba 2 (sam Edge) ma ten sam objaw. Wariant z Notes „Nawrót” (zimny start 2026-11-07 09:59Z, objaw już na ekranie profili, obraz nie wraca) nie został odtworzony: w seriach zanik zaczynał się na `browse`, a „nie wraca” wystąpiło tylko po wybudzeniu (próba 4); utożsamienie tego wariantu z próbą 4 w „Wynik” to wnioskowanie, nie obserwacja. Rozstrzygający odczyt DxgKrnl/OPM pochodzi z czytnika śladu poza repo (`bug23\etlread\`). Follow-upy: DW-144 (złagodzenie w produkcie po wybudzeniu), DW-145 (kontrola A-B-A na hubie i poziom HDCP 1 przez hub vs 2 wprost).
- Decision (2026-11-07 (auto), Sofia): zmiana aktywacji okna z bugu 18 (`6a6504e`: podniesienie okna kiosku nad pasek zadań w `ActivateWindow`) zostaje bez zmian i bez wpisu w rejestrze. Objaw wystąpił bez niej (próba 2, sam Edge), więc nie jest jego przyczyną ani lekarstwem; wariant C, który sprawdzałby jej wpływ, odpadł decyzją użytkownika. Wycofanie byłoby zmianą produktu bez potrzeby, a jej skutek dla okna kiosku sprawdza dalej odbiór (DW-40, S39).
