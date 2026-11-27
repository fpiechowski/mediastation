---
title: 'Technical research: HBO Max i Disney+ w MediaStation'
type: 'technical'
shape: 'select'
topic: 'HBO Max i Disney+ w MediaStation: DRM i jakość, reakcja na CDP, ToS, nawigacja D-padem, koszt drivera'
decision: 'Czy i w jakiej kolejności budować drivery HBO Max i Disney+ (przyszła inicjatywa „kolejne serwisy”, TODO.md pkt 5) oraz jaki zakres ma spike S12'
source: 'native run 2026-11-27 (2 rundy, 3 researcherów web) + import wcześniejszych badań (spike S1–S11, ToS) + lektura repo'
status: complete
preset: 'standard'
validation: 'normal'
machine: 'UM760 (host MEDIASTATION, płyta F7BSI, model EliteMini Series); tylko dokumenty, kod i web, bez aplikacji, Edge i logowania'
created: '2026-11-27'
updated: '2026-11-27'
claims_verified: 7
claims_unverified: 5
claims_disputed: 1
claims_overturned: 0
---

# Technical research: HBO Max i Disney+ w MediaStation

**Decyzja, której służy research:** czy MediaStation może dostać drivery HBO Max i Disney+ w modelu Netflixa (AD-1: własny launch przeglądarki i surowy CDP; AD-6: PageRuntime i ServiceDriver), w jakiej kolejności je budować i co musi sprawdzić spike S12 na UM760. Użytkownik wybrał te dwa serwisy 2026-11-27.

> [!WARNING]
> Strony pomocy obu serwisów i ich regulaminy renderuje JavaScript. Narzędzie do pobierania stron dostało puste strony, więc część oficjalnych zdań pochodzi z wyciągów wyszukiwarki, a nie z pełnej lektury. Raport oznacza to przy każdym takim twierdzeniu. Ocena ToS to szacunek ryzyka, a nie porada prawna.

## Executive summary

**Rekomendacja: najpierw HBO Max, potem Disney+. Oba drivery dopiero po S12, a S12 ma najpierw rozstrzygnąć jakość obrazu.** Nowej inicjatywy nie warto planować na „≥1080p jak Netflix”, bo oba serwisy oficjalnie deklarują w przeglądarce **720p**.

Trzy ustalenia przesądzają o wyniku:

1. **Jakość: oba serwisy deklarują 720p w przeglądarce.** Pomoc HBO Max pisze: „the highest resolution supported at HBOMax.com is 720p” [1]. To zdanie jest widoczne w 14 regionalnych kopiach strony, ale tylko w wyciągach wyszukiwarki. Disney+ w oficjalnej stronie z 2026-06-29 pisze, że przeglądarki komputerowe „are limited to 720p HD” [22], i potwierdza to drugi wydawca [23]. Doniesienia o 1080p w Edge (PlayReady) są tylko dla Disney+ i są sprzeczne [23][24]. Wymóg specu „co najmniej 1080p” dotyczy Netflixa. Dla nowych serwisów to decyzja użytkownika (sekcja „Otwarte pytania”). Pewność: średnia dla HBO Max, średnio-wysoka dla Disney+.
2. **Brak sygnałów wykrywania automatyzacji, ale ToS obu serwisów zakazuje jej wprost.** Trzy wyszukiwania nie dały żadnego doniesienia z lat 2024–2026 o blokadzie CDP, Playwrighta, Puppeteera ani Selenium. Na stronach logowania nie znaleziono nazwanego dostawcy anty-bot [12][37]. Brak doniesień to słaby dowód. Regulamin Disney+ zakazuje dostępu i **monitorowania** przez „robot, spider, script, or other automated means” [26]. Regulamin HBO Max zakazuje robotów i narzędzi do zbierania danych oraz blokowania reklam [40]. Disney+ jest pod tym względem ostrzejszy.
3. **Koszt i kruchość przemawiają za HBO Max.** HBO Max ma oficjalny model klawiatury w playerze (Space lub P, potem Tab lub strzałki, Esc) [4] i atrybuty `data-testid` [19], podobne do `data-uia` Netflixa. Disney+ ma player jako custom element `disney-web-player` [34], który Mozilla musiała poprawiać w 2025-04 i 2026-03 [34]. W 2026 Disney+ łączy się z Hulu w jedną aplikację [35][36], a w Polsce od 2026-11 dopuszcza reklamy we wszystkich planach [27].

**Największe zastrzeżenie:** jeśli S12 pokaże, że HBO Max w Edge daje tylko 720p, a Disney+ w Edge daje 1080p, kolejność trzeba odwrócić albo zmienić wymóg jakości. Tę odpowiedź da tylko pomiar na UM760 z prawdziwymi kontami.

## 1. Rozdzielczość, DRM i kodek w Edge i Chrome na Windows 11

### HBO Max

- **Oficjalnie 720p.** Strona pomocy 000002521 mówi, że HBOMax.com wspiera najwyżej 720p, a przy wyższej rozdzielczości ekranu wideo „might not play in full screen or may be clipped” [1]. Ta sama strona poleca aktualne Chrome, Firefox i Edge na Windows i nie podaje innego limitu dla żadnej przeglądarki [1]. Pewność średnia: tekst pochodzi z wyciągów wyszukiwarki, a strona ma tylko stopkę z datą ©2026.
- **4K, HDR10, Dolby Vision i Atmos tylko na wybranych urządzeniach.** Lista urządzeń w pomocy 000002523 wymienia TV, przystawki i konsole, a nie przeglądarki [2]. Strona trzecia cytuje HBO Max, że przeglądarki komputerowe nie są urządzeniami 4K [2].
- **Edge kontra Chrome:** użytkownicy rozszerzenia piszą, że w Chrome jest 720p, i polecają Edge dla „higher than 720p” [3]. Żadne źródło tego nie potwierdza. Pewność niska.
- **DRM:** nie znaleziono oficjalnej informacji o PlayReady SL3000, Widevine L1/L3 ani HDCP dla przeglądarki.
- **Wniosek:** dla HBO Max należy założyć 720p w obu przeglądarkach do czasu pomiaru S12.

### Disney+

- **Oficjalnie 720p.** Artykuł z 2026-07-19 cytuje oficjalną stronę Disney+ „data usage and streaming quality” z 2026-06-29: „4K streaming is not available on computer browsers, which are limited to 720p HD” [22]. Windows Report też podaje limit 720p dla wszystkich przeglądarek [23]. Status: `verified` (dwóch wydawców), pewność średnio-wysoka, bo nikt z nich nie jest Disneyem.
- **1080p w Edge: sporne.** Windows Report pisze, że Edge przez PlayReady „supports complete HD” [23]. W wątku Reddit z 2025-01-22 jeden użytkownik ma 1080p w Edge na Windows 11, a drugi pisze „only 720p on Windows… doesn't matter what browser” [24]. Stary wątek ResetEra (~2021–2022) mówi o 1080p tylko w Edge i o tym, że nowszy Edge też to stracił [25]. Status: `disputed`.
- **Aplikacja Disney+ dla Windows** jest według Windows Report nakładką na przeglądarkę z limitem 720p [24]. Nie jest więc lepszą ścieżką.
- **Pomoc „browser requirements”** poleca „the latest browser version available for your computer” [20]. Listy przeglądarek i rozdzielczości nie udało się odczytać [20][21].

### Co wiemy z własnego spike'u (Netflix)

Na UM760 Chrome 155 miał dostęp do PlayReady 3000, a mimo to Netflix wybrał w nim Widevine L3 [39]. Serwis sam wybiera system DRM i jakość dla przeglądarki. Dlatego deklaracja serwisu i pomiar mogą się różnić w obie strony, a sama dostępność PlayReady w Edge nie gwarantuje 1080p. CDM Widevine leży w katalogu instalacji i pusty profil gra od razu [39], więc dedykowany profil per serwis nie powinien blokować DRM.

## 2. Reakcja na sterowanie przez CDP

- **Mechanizm MediaStation (AD-1):** własny launch z konkretnym `--remote-debugging-port`, dedykowany `--user-data-dir`, surowe CDP bez `Runtime.enable`, bez Playwrighta i bez `--enable-spatial-navigation`. Konkretny port nie ustawia `navigator.webdriver` [39]. S12 ma sprawdzić tylko ten mechanizm, bez wariantów zakazanych przez spec.
- **HBO Max:** brak doniesień z lat 2024–2026 o blokadzie CDP, Puppeteera, Playwrighta, Selenium, trybu headless ani `navigator.webdriver` (wyszukiwanie „HBO Max puppeteer selenium blocked” dało tylko ogólne poradniki) (digest `hbomax-r1-1.md`). Logowanie bywa chronione zagadką („sometimes we'll ask you to solve a puzzle”) [11]. Ruch idzie przez CDN Akamai, ale to nie dowodzi użycia Akamai Bot Manager [12]. Pomoc każe wyłączyć blokery reklam i rozszerzenia przy błędach odtwarzania [1].
- **Disney+:** brak doniesień o błędach (np. kody 83, 39, 41) powiązanych z DevTools, Puppeteerem, Playwrightem, Selenium ani `webdriver`. Brak potwierdzonego dostawcy anty-bot; domena stoi na CDN Akamai [37].
- **Wniosek dla obu serwisów:** profil ryzyka jest dziś podobny do Netflixa przed spike'iem. Logowanie wpisuje użytkownik (OSK, AD-9), a nie automat, więc zagadka HBO Max przy logowaniu nie blokuje produktu. Pewność niska do czasu S12, bo dowodem jest brak doniesień.

## 3. Ryzyko ToS i konta

Wzór i skala ocen: `research-netflix-tos-risk` (OK, szare, ryzykowne) [40]. To szacunek ryzyka, nie opinia prawna.

### HBO Max

- **Tekst:** Terms of Use EMEA „Updated as of 6 October 2025”, Polska w §20.2(ii) [40]:
  - §15.3(b): „use any data mining, robots, […] or other data gathering and extraction tools on the Platform”;
  - §15.3(a): „modify […] or attempt to interfere with the operation of the Platform”;
  - §9.6: „You will not attempt to prevent the display of advertisements or use any ad blocker technology […]”.
- Polska wersja istnieje pod `/terms-of-use/pl-emea` (©2026 WarnerMedia Direct) [18], ale jej tekstu nie udało się odczytać. Cytaty z §15.3 i §9.6 pochodzą z lektury 2026-11-07 [40].
- **Egzekwowanie:** nie znaleziono działań przeciw rozszerzeniom. Teleparty działa z HBO Max [17], a rozszerzenia klikające „Skip” i „Next” oraz userscript ze skrótami są publiczne [9][10]. Stream Assistant blokuje też reklamy [9], czyli robi to, czego MediaStation nie może robić (§9.6).
- **Konto:** HBO Max egzekwuje zakaz współdzielenia hasła „agresywnie” od 2025-09 w USA, a WBD zapowiedziało rozszerzenie na cały świat w 2026 [14][15][16]. Kontrola gospodarstwa domowego może pokazać nowy ekran, który driver musi rozpoznać, a nie obchodzić.

### Disney+

- **Tekst:** Disney Terms of Use US, „Last Updated: May 24, 2024” [26]:
  - §2(B)(x): „access, monitor, copy or extract the Disney Products using a robot, spider, script, or other automated means”;
  - §2(B)(vi) i (ix): „modify”, „bypass, modify, defeat, tamper with or circumvent any of the functions or protections”;
  - §1(H): „We may terminate or suspend your access”.
- Słowa **„script”** i **„monitor”** obejmują wprost to, co robi page bundle: skrypt w stronie i odczyt stanu playera (`playbackInfo`).
- **Polska umowa subskrybenta (2026-09):** reklamy i treści sponsorowane są dopuszczalne we wszystkich planach, także Standard i Premium, a tańszy plan z reklamami wchodzi do Polski w 2026-11 [27]. Według Tabletowo umowa zakazuje blokowania reklam i pozwala zawiesić usługę po wykryciu blokera [28]. Tekstu umowy nie udało się odczytać [21].
- **Konto:** płatne współdzielenie („Extra Member”) działa od 2024-09 także w Europie, z jednym strumieniem dla dodatkowego członka [29][30]. GroupWatch zniknął 2023-09-18, a Teleparty nadal obsługuje Disney+ bez znanych blokad [31].

### Ocena mechanik (wzór z badania Netflixa)

| Mechanika | HBO Max | Disney+ | Podstawa |
|---|---|---|---|
| Bundle wstrzyknięty do każdego dokumentu | szare | szare, wyżej | HBO §15.3(a) [40]; Disney §2(B)(vi), (x) „script” [26] |
| Ring fokusu i `click()` na elementach | szare | szare | „modify” w obu [26][40] |
| Zaufane klawisze z listy (Space, strzałki) | OK | OK | odpowiednik klawiatury, którą player obsługuje sam [4][32] |
| Odczyt tytułu i stanu playera | szare | szare, wyżej | HBO „data gathering” [40]; Disney „monitor” [26] |
| Cokolwiek, co pomija, przyspiesza lub zasłania reklamę | **ryzykowne** | **ryzykowne** | HBO §9.6 [40]; Disney PL: zawieszenie po wykryciu blokera [28] |
| Automatyczny wybór profilu, logowanie skryptem | ryzykowne (zagadka [11]) | ryzykowne | „automated means” [26][40] |
| Live checki na prawdziwym koncie | szare | szare, wyżej | jak R7 w badaniu Netflixa [40] |

**Wniosek:** prywatny użytek ma niskie ryzyko dla obu serwisów, podobnie jak dla Netflixa. Disney+ ma ostrzejsze brzmienie („script”, „monitor”) i w Polsce reklamy we wszystkich planach, więc jest bardziej narażony. Driver każdego serwisu musi mieć regułę R1: **reklam nie dotykamy** (bez pomijania, bez przyspieszania, bez zasłaniania, bez wyciszania w czasie reklamy).

## 4. Nawigacja D-padem i reguła Back

### HBO Max

- **Player ma oficjalną obsługę klawiatury:** Space lub P zatrzymuje i pokazuje kontrolki, potem Tab lub strzałka przesuwa fokus między kontrolkami, Esc zamyka kontrolki, a drugie Esc wychodzi z playera [4]. Pewność średnia (wyciąg wyszukiwarki). To mapuje się prosto na D-pad i może zmniejszyć potrzebę własnej mapy fokusu na `/watch`.
- **F** daje pełny ekran; przewijanie i głośność strzałkami dodają dopiero rozszerzenia [5]. Player słucha klawiszy globalnie: przy jednym rozszerzeniu „every key press is read twice by Max” [7].
- **SPA:** strona używa `pushState` i nie przeładowuje dokumentu [6]. To pasuje do PageRuntime, które już obsługuje zmianę ekranu bez nawigacji (`recognizeScreen`, `onTick`).
- **Selektory:** jedyny potwierdzony to `[data-testid="CueBoxContainer"]` dla napisów (wrapper PiP Mozilli) [19]. Wzorzec `data-testid` jest prawdopodobny także dla innych kontrolek, ale to wniosek z jednego selektora. Stream Assistant używa tylko ogólnych selektorów (`button[aria-label="Skip intro"]`, `[role="button"]`, `[role="slider"]`) [9].
- **Kruchość:** nakładka Firefoxa dla HBO Max zepsuła się w 2022, bo „HBO Max changed their player and some urls” [8] (historyczne). AutoSkip ostatnio zaktualizowano w 2023-05 [10].

### Disney+

- **Klawisze playera (nieoficjalne):** Space pauza, strzałki w lewo i w prawo o 10 s, M wycisza. Według twórcy rozszerzenia klawisze przestają działać po wyjściu z pełnego ekranu, aż użytkownik kliknie stronę [32]. Oficjalnej strony skrótów nie znaleziono.
- **Selektory:** player to custom element `disney-web-player`, przycisk wyciszenia to `toggle-mute-button`, a napisy to `.TimedTextOverlay`, `.hive-subtitle-renderer-line` (USA) i `.shaka-text-container span` (poza USA) [34]. Mozilla nie używa `shadowRoot`, ale dostaje się do playera przez `.wrappedJSObject`, czyli API tylko z Firefoxa [34]. Czy kontrolki leżą w shadow DOM, nie wiadomo. Jeśli tak, mapa fokusu będzie wymagać przejścia przez `shadowRoot`, którego silnik fokusu dziś nie zna.
- **Kruchość:** Mozilla zmieniała nakładkę 2025-04-09 i 2026-03-02 („so all controls work”) [34]. Pasek postępu pojawia się w DOM i znika przy najechaniu [33]. Rozszerzenie ocen Disney+ zarchiwizowano 2025-12-16, bo autor nie nadążał z aktualizacjami [38]. Połączenie z Hulu w jedną aplikację w 2026 zapowiada dużą zmianę UI [35][36].

### Oba serwisy

- **Tryb TV w przeglądarce:** nie znaleziono trybu „10-foot” dostępnego przez adres albo user agent w żadnym serwisie. Driver musi pracować na UI desktopowym, jak dla Netflixa.
- **Reguła Back:** nie znaleziono żadnych danych o historii przeglądarki w obu serwisach. Wzór z Netflixa (`watch` → `history.back()`, modal → zamknij, `browse` → wyjdź) [39] trzeba zmierzyć w S12. Back pilota i tak przechwytuje warstwa Windows [39], więc ta część się nie zmienia.
- **Ekran profili:** Teleparty dla HBO Max prowadzi przez wybór profilu do strony głównej [17]. Oba serwisy mają profile, więc driver potrzebuje ekranu `profiles` jak w Netflixie.

## 5. Koszt drivera i ryzyka

### Punkt odniesienia: Netflix (repo, master 37c4012) [41]

- Driver: 1441 linii TS produkcyjnych (`driver.ts` 822, panel napisów 323), 11 289 linii testów, 12 oczyszczonych fixture'ów DOM, `manifest.json`.
- Narzędzia: 5 live checków Netflixa, kontrola OSK i 3 skrypty zrzutu i sond (razem 5265 linii).
- Tickety: `epic-netflix-dpad` 39 i `epic-netflix-stabilization` 14. Część z nich zbudowała wspólny PageRuntime, silnik fokusu i smoke, więc nie jest kosztem samego drivera.
- Kalendarz: pierwszy commit w folderze drivera 2026-10-29, ostatni 2026-11-27, czyli około 4 tygodni i 38 commitów.

### Co nowy driver dostaje za darmo

Kontrakt `ServiceDriver` (`onAction`, `onBack`, `recognizeScreen`, `onTick`, `playbackInfo`, `holdsPause`, `closePath`, `passesRawKeys`, `onOskClosed`, `onPause`), silnik fokusu z ringiem, pauzę, wznowienie, fakty playback, OSK, BrowserHost z adopcją i reconnektem, warstwę Windows dla Home i Back oraz moduł live checków [41]. Spec wymaga, żeby nowy serwis był tylko wpisem w `apps.json` i katalogiem drivera, bez zmian w kodzie hosta.

### Szacunek per serwis

Szacunek jest własny i ma niską pewność. Opiera się na koszcie Netflixa bez części wspólnej.

| Pozycja | HBO Max | Disney+ |
|---|---|---|
| Ekrany do rozpoznania | profile, home, szczegóły tytułu, wyszukiwanie, player, reklama, błąd, limit lub kontrola gospodarstwa | to samo plus nowy UI po połączeniu z Hulu |
| Mapa fokusu | częściowo natywna w playerze (Tab, strzałki [4]); własna na home i w wyszukiwarce | własna wszędzie; możliwy shadow DOM w playerze [34] |
| Driver (produkcja) | ok. 700–1000 linii | ok. 900–1300 linii |
| Tickety | ok. 12–18 (jeden epic) | ok. 15–22 (jeden epic) |
| Live checki | 3–4 na wzór `check-netflix-*` | 3–4 |
| Zmiany poza driverem | prawdopodobnie żadne; do sprawdzenia: lista zaufanych klawiszy (Tab, Escape) w AD-7 | jak HBO Max, plus obsługa `shadowRoot` w silniku fokusu, jeśli S12 ją potwierdzi |

### Ryzyka

| Ryzyko | HBO Max | Disney+ |
|---|---|---|
| Jakość poniżej 1080p | wysokie: oficjalnie 720p [1] | wysokie: oficjalnie 720p, 1080p w Edge sporne [22][24] |
| Wykrywanie CDP | niskie (brak doniesień) | niskie (brak doniesień) |
| ToS i konto | średnie: §15.3, §9.6 [40], kontrola gospodarstwa 2026 [14] | średnio-wysokie: „script”, „monitor” [26], reklamy we wszystkich planach PL [27] |
| Kruchość UI | średnie: SPA [6], zmiany playera [8] | wysokie: zmiany 2025–2026 [34], połączenie z Hulu [35] |
| Reklamy w playerze | tylko plan z reklamami [13] | od 2026-11 możliwe w każdym planie PL [27] |

### Rekomendacja kolejności

1. **HBO Max jako pierwszy driver.** Tańszy (oficjalny model klawiatury, `data-testid`, SPA bez przeładowań) i mniej narażony na ToS. Pewność średnia.
2. **Disney+ jako drugi.** Odłożyć start do czasu, gdy połączona aplikacja Disney+ i Hulu będzie na stronie w Polsce, bo inaczej driver trzeba będzie pisać dwa razy. Pewność średnia.
3. **Warunek odwrócenia:** jeśli S12 pokaże 1080p tylko w Disney+ (Edge) i użytkownik utrzyma wymóg 1080p, pierwszy jest Disney+. Jeśli oba dają tylko 720p, a użytkownik nie przyjmie 720p, inicjatywa nie ma sensu w modelu przeglądarki.

## Wnioski międzywymiarowe

- **Jakość przesądza wcześniej niż koszt.** Oba serwisy deklarują 720p [1][22], więc pierwsze pytanie do użytkownika nie dotyczy kolejności, tylko tego, czy 720p na TV 1080p z 3 m jest akceptowalne.
- **Reklamy łączą ToS z D-padem.** W Disney+ PL reklamy mogą się pojawić w każdym planie [27], a w HBO Max w planie z reklamami [13]. Driver musi rozpoznać ekran reklamy jako stan „nie dotykam”, a jednocześnie nie może zablokować Back i Home. To nowy rodzaj ekranu, którego Netflix w MVP nie ma.
- **Tańszy serwis jest też bezpieczniejszy prawnie.** HBO Max wymaga mniej wstrzykniętej logiki (natywna obsługa klawiatury [4]), więc ma mniej „szarego” kodu w stronie.
- **Kontrola gospodarstwa domowego jest wspólnym trendem** (HBO Max 2025–2026 [14][15][16], Disney+ od 2024 [29], Netflix ekran `limit`). Ekran tego typu musi być w driverze od pierwszego ticketu, jak `limit` w Netflixie.

## Rekomendacje

1. **Przed inicjatywą:** zapytać użytkownika, czy 720p jest akceptowalne dla HBO Max i Disney+ (decyzja „Done when” nowej inicjatywy). Pewność podstawy: średnia [1][22].
2. **S12 przed slicingiem**, w zakresie z sekcji niżej. Feeds: ticket spike'a w nowej inicjatywie, AD-1 (tabela serwis → przeglądarka), AD-6.
3. **Reguła architektury R1 dla wszystkich driverów:** bez pomijania, przyspieszania, zasłaniania i wyciszania reklam; bez automatycznego logowania i wyboru profilu. Feeds: AD-6 lub nowe AD w architekturze. Pewność wysoka dla brzmienia [26][40].
4. **Kolejność: HBO Max, potem Disney+** po połączeniu z Hulu. Pewność średnia, warunki odwrócenia w sekcji 5.
5. **Przed driverem Disney+:** przeczytać polską umowę subskrybenta w przeglądarce z JavaScriptem (szukać „robot”, „skrypt”, „zautomatyzowane”, „reklam”). Feeds: badanie ToS. Dziś opieramy się na tekście US [26] i relacjach prasy [27][28].

## Spike S12 na UM760: pytania i proponowany zakres

### Pytania, na które odpowie tylko S12

1. Jaką rozdzielczość, kodek i bitrate daje HBO Max w Edge, a jaką w Chrome, przy launchu MediaStation (port, własny profil, `--kiosk`, `--autoplay-policy`)? To samo dla Disney+.
2. Który system DRM wybiera każdy serwis w każdej przeglądarce (PlayReady, Widevine L3)?
3. Czy któryś serwis reaguje na podłączony klient CDP z listy metod AD-1 (błąd, niższa jakość, captcha, wylogowanie)?
4. Jak wygląda DOM ekranów: profile, home, szczegóły, wyszukiwanie, player, reklama, błąd, limit lub kontrola gospodarstwa? Czy kontrolki playera Disney+ są w shadow DOM?
5. Czy zaufane klawisze z CDP (strzałki, Tab, Enter, Space, Escape) przesuwają natywny fokus poza playerem? Czy fokus jest widoczny?
6. Jak działa `history.back()` i Escape na każdym ekranie? Jaka jest deterministyczna reguła Back?
7. Czy po 30 min pauzy w zminimalizowanym oknie `video.play()` wznawia odtwarzanie bez błędu licencji?
8. Jak serwis pokazuje reklamę i czy driver może ją rozpoznać bez dotykania (plan z reklamami, jeśli użytkownik go ma)?
9. Czy serwis pokazuje wybór profilu po każdym starcie i po wybudzeniu z Modern Standby?
10. Czy `Input.insertText` działa w polu wyszukiwania i czy uruchamia wyniki?

### Proponowany zakres

- **Warunki:** UM760, monitor lub TV 1920×1080, Edge i Chrome w bieżącej wersji, konta użytkownika na HBO Max i Disney+ (logowanie i wybór profilu robi użytkownik, nie skrypt). Jedna sesja na żywo naraz, jak dla Netflixa.
- **Mechanizm:** tylko wariant ze specu: własny launch i surowe CDP bez `Runtime.enable`. Bez Playwrighta i bez negatywnej kontroli z `webdriver=true`, bo spec ich zakazuje, a odpowiedź na pytanie 3 nie wymaga ich.
- **Kroki per serwis:**
  1. S12.1 jakość: 2 tytuły po 5 min w pełnym ekranie w Edge i Chrome; `videoWidth`, `videoHeight`, `getVideoPlaybackQuality()`, `edge://media-internals` i `chrome://media-internals` (kodek, bitrate, rozdzielczość), system DRM z `trackKeySystems` w trybie smoke. Kryterium: liczby per przeglądarka.
  2. S12.2 CDP: przebieg bez klienta i z klientem; porównać jakość, błędy i ekrany.
  3. S12.3 DOM: zrzut i oczyszczenie ekranów na wzór `netflix-dump-screens.mjs`, bez treści i bez danych konta.
  4. S12.4 klawisze i fokus: zaufane klawisze na każdym ekranie; zapisać, które ekrany obsługują je same.
  5. S12.5 Back: `history.back()` i Escape na każdym ekranie, dwa przebiegi.
  6. S12.6 pauza: 30 min w zminimalizowanym oknie, wznowienie `video.play()`.
  7. S12.7 reklamy i limit: tylko obserwacja, jeśli plan je pokazuje.
- **Czas:** ok. jeden dzień pracy na serwis, z użytkownikiem tylko przy logowaniu.
- **Wynik:** tabela serwis × przeglądarka (jakość, DRM, reakcja na CDP), fixture'y, reguła Back i decyzja o kolejności. Wynik wraca do tego raportu przez Deepen.

## Otwarte pytania

- **Czy 720p jest akceptowalne?** Odpowiada użytkownik. Od tego zależy, czy inicjatywa ma sens w modelu przeglądarki.
- **Czy użytkownik ma konta na obu serwisach i jaki plan** (z reklamami czy bez)? Bez kont S12 nie ruszy.
- **Pełny tekst polskich regulaminów** obu serwisów: wymaga przeglądarki z JavaScriptem, a nie live checków. Może to zrobić sesja badawcza z narzędziem renderującym strony.
- **Data połączenia Disney+ i Hulu w Polsce:** brak daty [35][36]; obserwować przy Refresh.
- **Czy Google lub Microsoft zaostrzą `--remote-debugging-port`** (ryzyko wspólne z Netflixem, opisane w badaniu sterowania [39]).

## Źródła

| # | Wspiera | Wydawca | Data publikacji | Dostęp | Pewność |
|---|---|---|---|---|---|
| [1] | HBO Max: najwyżej 720p na HBOMax.com; polecane przeglądarki; wyłączyć blokery przy błędach | [HBO Max Help 000002521](https://help.hbomax.com/US-en/answer/detail/000002521) | brak (stopka ©2026) | 2026-11-27 | średnia (wyciągi wyszukiwarki, `unverified`) |
| [2] | HBO Max: 4K/HDR tylko na wybranych urządzeniach, nie w przeglądarce | [HBO Max Help 000002523](https://help.hbomax.com/us-en/answer/Detail/000002523); [ClearPlay](https://help.clearplay.com/docs/how-do-i-get-4k-resolution) | brak | 2026-11-27 | średnia |
| [3] | Użytkownicy: 720p w Chrome, Edge może więcej | [Extpose](https://extpose.com/ext/mhhjhenlaboidpdhhjhhboeinokpohpl) | brak | 2026-11-27 | niska |
| [4] | HBO Max: klawisze playera (Space/P, Tab/strzałki, Esc) | [HBO Max Help 000001154](https://help.hbomax.com/cz-en/Answer/Detail/000001154) | brak | 2026-11-27 | średnia (wyciąg) |
| [5] | HBO Max: F pełny ekran; strzałki dopiero w rozszerzeniach | [Chrome Web Store](https://chromewebstore.google.com/detail/hoojchigglbjpglngfnhbdfnfhiddnno) | brak | 2026-11-27 | niska |
| [6] | HBO Max jako SPA (`pushState`) | [Greasy Fork](https://greasyfork.org/discussions/development/123273-script-works-only-on-chrome-console) | brak | 2026-11-27 | niska |
| [7] | Player HBO Max czyta klawisze globalnie | [Chrome Web Store: HBO Max Extended](https://chrome.google.com/webstore/detail/hbo-max-extended-tools-to/pbgnkecgdngdnlepfhmejeedabnaemhf) | brak | 2026-11-27 | niska |
| [8] | Zmiana playera i adresów HBO Max zepsuła nakładkę Firefoxa | [Mozilla Bugzilla 1798963](https://bugzilla.mozilla.org/show_bug.cgi?id=1798963) | 2022 | 2026-11-27 | średnia (historyczne) |
| [9] | Stream Assistant: ogólne selektory, blokuje reklamy | [GitHub CHJ85/Stream-Assistant](https://raw.githubusercontent.com/CHJ85/Stream-Assistant/main/main.user.js) | brak | 2026-11-27 | wysoka |
| [10] | AutoSkip HBO Max (Skip, Next), ostatnia aktualizacja 2023-05 | [Mozilla AMO](https://addons.mozilla.org/addon/hbo-max-autoskip/) | 2023-05 | 2026-11-27 | średnia |
| [11] | Logowanie HBO Max bywa chronione zagadką | [HBO Max Help: sign in](https://help.hbomax.com/signin) | brak | 2026-11-27 | średnia (wyciąg) |
| [12] | hbomax.com na CDN Akamai | [Netify](https://www.netify.ai/resources/hostnames/www.hbomax.com) | brak | 2026-11-27 | średnia |
| [13] | HBO Max: reklamy w planie z reklamami, Standard i Premium bez | [HBO Max Help 000002520](https://help.hbomax.com/gb/Answer/Detail/000002520); [AdGuard](https://adguard.com/en/blog/ai-casino-ads-hbo-streaming.html) | 2025–2026 | 2026-11-27 | średnia |
| [14] | HBO Max: egzekwowanie zakazu współdzielenia od 2025-09 | [Fortune](https://fortune.com/2025/08/08/hbo-max-password-sharing-crackdown/) | 2025-08-08 | 2026-11-27 | wysoka (`verified` z [15][16]) |
| [15] | HBO Max: współdzielenie, rozszerzenie globalne | [heise](https://heise.de/-11192148) | 2026 | 2026-11-27 | wysoka |
| [16] | WBD Q4 2025: egzekwowanie globalne w 2026 | [TheWrap](https://www.thewrap.com/?p=7965381) | 2026 | 2026-11-27 | wysoka |
| [17] | Teleparty działa z HBO Max; link prowadzi przez wybór profilu | [Windows Report](https://windowsreport.com/hbo-max-teleparty-not-working/) | brak | 2026-11-27 | niska |
| [18] | Istnieje polska wersja ToS HBO Max (tekst nieodczytany) | [HBO Max ToS pl-emea](https://www.hbomax.com/terms-of-use/pl-emea) | ©2026 | 2026-11-27 | wysoka (istnienie) |
| [19] | HBO Max: `[data-testid="CueBoxContainer"]` | [Mozilla hbomax.js](https://raw.githubusercontent.com/mozilla-firefox/firefox/main/browser/extensions/pictureinpicture/video-wrappers/hbomax.js) | brak | 2026-11-27 | wysoka (selektor) |
| [20] | Disney+: wymagania przeglądarki („latest browser version”) | [Disney+ Help](https://help.disneyplus.com/en-GB/article/disneyplus-en-it-computer-browser-requirements) | brak | 2026-11-27 | średnia (wyciąg) |
| [21] | Disney+: umowa odsyła do pomocy; jakość zależy od urządzenia | [Disney+ Subscriber Agreement](https://www.disneyplus.com/legal/subscriber-agreement) | brak | 2026-11-27 | średnia (wyciąg) |
| [22] | Disney+: przeglądarki ograniczone do 720p HD (cytat strony z 2026-06-29) | [StarryHope](https://www.starryhope.com/chromebooks/netflix-chromebook-streaming-caps/) | 2026-07-19 | 2026-11-27 | średnio-wysoka (`verified` z [23]) |
| [23] | Disney+: 720p w przeglądarkach; Edge „complete HD” przez PlayReady | [Windows Report](https://windowsreport.com/best-browser-disney-plus/) | brak | 2026-11-27 | niska (sprzeczne wewnętrznie) |
| [24] | Disney+: 1080p w Edge sporne; aplikacja Windows to nakładka 720p | [Reddit r/DisneyPlus (mirror)](https://reddit.birdcat.cafe/r/DisneyPlus/comments/1i7nbfl/); [Windows Report](https://windowsreport.com/disney-plus-is-coming-to-windows-11-and-microsoft-store-soon/) | 2025-01-22 | 2026-11-27 | niska (`disputed`) |
| [25] | Disney+: 1080p tylko w Edge (stare) | [ResetEra](https://www.resetera.com/threads/why-full-hd-4k-is-not-working-on-disney-via-browser.252273/) | ~2021–2022 | 2026-11-27 | niska (historyczne) |
| [26] | Disney ToU: §2(B)(x) „script”, „monitor”; §2(B)(vi), (ix); §1(H) | [Disney Terms of Use](https://disneytermsofuse.com/english/) | 2024-05-24 | 2026-11-27 (także 2026-11-07) | wysoka |
| [27] | Disney+ PL 2026-09: reklamy we wszystkich planach, plan z reklamami od 2026-11 | [CHIP.pl](https://www.chip.pl/2026/09/disney-plus-zaktualizowal-regulamin-i-zdradza-szczegoly) | 2026-09-23 | 2026-11-27 | średnia (`unverified`) |
| [28] | Disney+ PL: zakaz blokowania reklam, zawieszenie po wykryciu | [Tabletowo](https://www.tabletowo.pl/disney-plus-zablokuje-wspoldzielenie-konta) | ~2024 | 2026-11-27 | średnia |
| [29] | Disney+ płatne współdzielenie od 2024-09 | [The Walt Disney Company](https://thewaltdisneycompany.com/paid-sharing-disney-explainer/) | 2024-09 | 2026-11-27 | wysoka (`verified` z [30]) |
| [30] | Disney+ płatne współdzielenie | [MacRumors](https://www.macrumors.com/2024/09/26/disney-crackdown-account-sharing-paid-plan/) | 2024-09-26 | 2026-11-27 | wysoka |
| [31] | GroupWatch usunięty; Teleparty obsługuje Disney+ | [TechRadar](https://www.techradar.com/streaming/disney-plus-just-removed-one-of-its-best-friends-and-family-focused-features) | 2023-09 | 2026-11-27 | średnia |
| [32] | Disney+: klawisze playera (nieoficjalne); klawisze gasną po wyjściu z pełnego ekranu | [Android Authority](https://androidauthority.com/disney-plus-keyboard-shortcuts-1067100) | 2021-07 | 2026-11-27 | średnia |
| [33] | Disney+: zmiany strony psujące rozszerzenia; pasek postępu dodawany przy najechaniu | [Thomas Park](https://thomaspark.co/2020/05/no-scary-parts-a-browser-extension-for-skipping-scary-scenes-in-disney-movies/) | 2020+ | 2026-11-27 | średnia (historyczne) |
| [34] | Disney+: `disney-web-player`, `toggle-mute-button`, selektory napisów; zmiany 2025-04 i 2026-03 | [Mozilla disneyplus.js](https://raw.githubusercontent.com/mozilla-firefox/firefox/main/browser/extensions/pictureinpicture/video-wrappers/disneyplus.js) | 2026-03-02 | 2026-11-27 | wysoka |
| [35] | Hulu w Disney+, wspólna aplikacja w 2026 | [Variety](https://au.variety.com/2025/digital/global/hulu-app-phased-out-disney-plus-fully-integrating-26214/) | 2025-08 | 2026-11-27 | wysoka (`verified` z [36]) |
| [36] | Hulu w Disney+, harmonogram | [TVLine](https://tvline.com/news/hulu-app-disney-plus-combining-schedule-pricing-1235485863) | 2025-08 | 2026-11-27 | wysoka |
| [37] | disneyplus.com na CDN Akamai | [Netify](https://www.netify.ai/resources/hostnames/www.disneyplus.com) | brak | 2026-11-27 | średnia |
| [38] | Rozszerzenie ocen Disney+ zarchiwizowane 2025-12-16 | [GitHub onikienko](https://github.com/onikienko/disney-plus-ratings-extension) | 2025-12-16 | 2026-11-27 | wysoka |
| [39] | Spike S1–S11 na UM760: DRM i jakość Netflixa, CDP, CDM w katalogu instalacji, Back przez Windows | [Badanie sterowania przeglądarką (import)](imports/prior-research-excerpts.md) | 2026-10-12..14 | 2026-11-27 | wysoka (pomiar własny, tylko Netflix) |
| [40] | HBO Max ToU EMEA 2025-10-06: §15.3(a), (b), §9.6; wzór oceny ToS | [Badanie ToS Netflixa (import)](imports/prior-research-excerpts.md), oryginał [HBO Max ToU EMEA](https://www.hbomax.com/terms-of-use/en-emea) | 2025-10-06 | 2026-11-07 | wysoka |
| [41] | Koszt drivera Netflixa w repo | [Digest z repo](digests/cost-baseline-repo.md) | 2026-11-27 | 2026-11-27 | wysoka (fakty z repo; szacunek własny niski) |

## Staleness map

Tabela pochodzi z `recon_kit.py staleness` (2026-11-27). Okna świeżości z pakietu technicznego: wersje i kompatybilność 1 mies., ekosystem 6 mies., landscape 12 mies., wzorce 24 mies. Twierdzenia ToS mają okno 6 mies., bo oba serwisy zmieniły regulaminy w ciągu ostatniego roku.

| Twierdzenie | Klasa | Publikacja | Re-check | Stan |
|---|---|---|---|---|
| [1] HBO Max: 720p w przeglądarce | wersje | 2026-11 | 2026-12-01 | świeże; zastąpić wynikiem S12 |
| [22] Disney+: przeglądarki 720p | wersje | 2026-07 | 2026-08-01 | ⚠️ przeterminowane wg publikacji; strona źródłowa z 2026-06-29 |
| [24] Disney+: 1080p w Edge (sporne) | wersje | 2025-01 | 2025-02-01 | ⚠️ przeterminowane; odpowie S12 |
| [19][34] selektory HBO Max i Disney+ | ekosystem | 2026-03 | 2026-09-01 | ⚠️ przeterminowane wg ostatniego commitu; plik czytany 2026-11-27 |
| [26] Disney ToU: „script”, „monitor” | ToS | 2024-05 | 2024-11-01 | ⚠️ przeterminowane wg publikacji; strona nadal z tą datą 2026-11-27 |
| [40] HBO Max ToU EMEA §15.3, §9.6 | ToS | 2025-10 | 2026-04-01 | ⚠️ przeterminowane; przeczytać wersję pl-emea [18] |
| [27] Disney+ PL: reklamy we wszystkich planach | ToS | 2026-09 | 2027-03-01 | świeże |
| [14] HBO Max: współdzielenie globalnie w 2026 | landscape | 2025-08 | 2026-08-01 | ⚠️ przeterminowane; sprawdzić stan w Polsce |
| [35] Disney+ i Hulu: wspólna aplikacja w 2026 | landscape | 2025-08 | 2026-08-01 | ⚠️ przeterminowane; sprawdzić datę dla Polski |
| brak doniesień o wykrywaniu automatyzacji | landscape | 2026-11 | 2027-11-01 | świeże |
| [4] HBO Max: klawisze playera | wzorce | 2026-11 | 2028-11-01 | świeże |

**Najwcześniejszy re-check wg dat publikacji: 2024-11-01 (regulamin Disney, [26]); 7 z 11 twierdzeń jest przeterminowanych wg daty publikacji, choć strony czytano 2026-11-27. Najbliższy re-check świeżego twierdzenia: 2026-12-01 ([1]).** Przed startem inicjatywy trzeba odświeżyć twierdzenia o jakości ([1], [22], [24]) albo zastąpić je wynikiem S12.
