---
id: 4
type: story
title: "MediaStation-Setup.exe instaluje, naprawia, cofa błąd i odinstalowuje po polsku i po angielsku"
parent: epic-instalator
covers: [E06-REQ-02, E06-REQ-04, E06-REQ-09, E06-REQ-10, E06-REQ-11, E06-REQ-12, E06-REQ-13]
okrs: [OKR-3, OKR-4]
invariants: [INV-5, INV-7, INV-8]
after: [1, 2, 3]
refined: true
hitl: false
risk: high
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-234"
remote: "nimbalyst://MED-234"
tracker_status: backlog
---

# MediaStation-Setup.exe instaluje, naprawia, cofa błąd i odinstalowuje po polsku i po angielsku

## Description

`tools/package.ps1` buduje `MediaStation-Setup.exe` z tą samą zawartością co zip. Skrypt Inno daje okno, rozpakowanie, wpis „Aplikacje”, cofnięcie i pytanie przy odinstalowaniu. Reguły MediaStation wykonują tryby z biletów 6.2 i 6.3. Ten bilet dodaje tryb `--autostart-state` z kodem 24 (`AutostartOff`). Sposób na pole wyboru daje spike 6.1. Bilet 6.5 publikuje ten plik i uruchamia pełną próbę.

## Requirements

- **E06-REQ-09 — Bez administratora:** instalator shall instalować bez praw administratora w `%LOCALAPPDATA%\Programs\MediaStation`.
- **E06-REQ-09 — Blokada:** IF Windows jest starszy niż 11 albo nie x64, THEN instalator shall zablokować instalację z powodem.
- **E06-REQ-09 (OKR-3) — Ostrzeżenia:** IF brakuje Edge albo Moonlight albo Moonlight jest starszy niż 6.2.0, THEN instalator shall pokazać tekst z linkiem i pozwolić iść dalej.
- **E06-REQ-09 — WebView2:** WHEN WebView2 Runtime nie ma, instalator shall uruchomić dołączony bootstrapper przed zmianą plików MediaStation i potem ponownie odczytać `pv`.
- **E06-REQ-09 — Porażka WebView2:** IF `pv` nadal nie ma, THEN instalator shall pokazać stronę zatrzymanej instalacji i niczego w MediaStation nie zmienić.
- **E06-REQ-02 — Nowsza wersja:** IF zainstalowana wersja jest nowsza, THEN instalator shall powiedzieć to na pierwszej stronie i skończyć bez zmian i bez zamykania MediaStation.
- **E06-REQ-04 — Pole startu:** instalator shall pokazać pole według `--autostart-state` zainstalowanego exe (tabela w AD-32), a `--autostart on|off` podać tylko wtedy, gdy użytkownik zmienił pole.
- **E06-REQ-04 — Odczyt startu:** WHEN MediaStation.exe dostaje `--autostart-state`, MediaStation shall skończyć się kodem 0 przy włączonym wyzwalaczu „at logon” i kodem 24 przy wyłączonym, niczego nie zmieniając.
- **E06-REQ-10 — Kolejność:** WHEN użytkownik naciśnie „Zainstaluj”, instalator shall wykonać kroki 0–6 z AD-32.
- **E06-REQ-10 — Zachowanie:** WHEN instalator naprawia albo aktualizuje, instalator shall zostawić `config\`, `data\` i `profiles\` bez zmian (INV-5).
- **E06-REQ-11 — Cofnięcie:** IF krok 3, 4 albo 5 się nie uda, THEN instalator shall usunąć nowy katalog, przywrócić `.old`, uruchomić stare zadanie i podać przyczynę.
- **E06-REQ-12 — Pytanie:** WHEN użytkownik odinstalowuje, okno shall pytać „Odinstalować MediaStation?” z pustym polem o dane i wywołać `--unregister` bieżącej wersji.
- **E06-REQ-12 — Ostatnia strona (UX-48):** WHEN odinstalowanie się skończy, okno shall pokazać tytuł i akapity z tabeli „Ostatnia strona” w EXPERIENCE, „Odinstalowanie”, w jej kolejności, z tekstami PL i EN z tej tabeli, wybrane tylko z kodu wyjścia, faktów z `--result-file` (AD-32) i pola użytkownika.
- **E06-REQ-12 — Tytuł:** okno shall mieć tytuł „MediaStation jest odinstalowana” tylko przy kodzie 0 i 23, a przy każdym innym „Odinstalowanie nie doszło do końca”.
- **E06-REQ-12 — Dane zostały:** WHEN pole było puste, a okno zna `dataFolder`, okno shall podać ten folder przy kodzie 0 i przy kodzie 23 ze szczegółami; zdanie o ponownej instalacji shall stać tylko przy `dataFolderDefault=1`.
- **E06-REQ-12 — Dane usunięte:** WHEN pole było zaznaczone, okno shall pokazać „Ustawienia i zalogowania są usunięte” tylko przy kodzie 0.
- **E06-REQ-12 — Odmowa:** IF okno dostanie `dataRefused=1` przy kodzie 23, THEN okno shall pokazać akapit odmowy zamiast akapitu o danych i nie podać folderu danych.
- **E06-REQ-12 — Plik i kopia klucza:** IF okno dostanie `leftFolder` albo `keyContainerLeft=1` przy kodzie 23, THEN okno shall pokazać akapit o plikach z tym folderem, akapit o kopii klucza bez folderu albo oba, najpierw o plikach; przy `dataRefused=1` akapit o kopii klucza shall nie mieć ostatniego zdania.
- **E06-REQ-12 — Brak faktów (AD-32):** IF kod to 23 bez `leftFolder`, `keyContainerLeft` i `dataRefused` albo pliku exe nie ma, THEN okno shall pokazać pod tytułem tylko akapit „Nie wiadomo, co zostało”, bez folderu i bez zdania o usuniętych danych.
- **E06-REQ-12 — Zatrzymanie (AD-32):** IF kod jest inny niż 0 i 23, THEN odinstalowanie shall się zatrzymać i zostawić katalog instalacji i wpis w „Aplikacje”, a okno shall pokazać pod tytułem tylko akapit „Odinstalowanie zatrzymane”.
- **E06-REQ-12 — Druga próba:** WHEN użytkownik odinstalowuje jeszcze raz po zatrzymaniu, okno shall zadać to samo pytanie z pustym polem i wykonać całe odinstalowanie.
- **E06-REQ-13 (OKR-4) — Języki:** instalator shall brać polskie albo angielskie teksty z plików `.isl` zbudowanych ze słowników Core.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: zawartość i nazwa zip, który bierze Updater; paczka bez `.pdb`, `.map` i źródeł (AD-33).
- Poza biletem: podpis kodu, MSIX, winget, instalowanie Moonlight, publikacja (6.5). Strony licencji nie ma, dopóki nie ma tekstu.

## Verification

Próba lokalna: testowa kompilacja z zaślepką zamiast `MediaStation.exe`, z osobnym AppId, folderem w `%TEMP%` i zadaniem, w trybie cichym.

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E06-REQ-10 | pierwsza instalacja, potem naprawa | kroki w kolejności AD-32, dane bez zmian | próba lokalna, log zaślepki |
| E06-REQ-02 | zaślepka daje kod 20 | zero zmian | próba lokalna |
| E06-REQ-11 | błąd w kroku 3, 4 i 5 | stary katalog i start starego zadania | próba lokalna |
| E06-REQ-09 | brak `pv` i zawodzący bootstrapper (podstawienie tylko w teście) | instalacja zatrzymana, nic nie zmienione | próba lokalna |
| E06-REQ-12 | odinstalowanie z wyborem i bez | właściwy argument `--unregister` | próba lokalna |
| E06-REQ-04 | zaślepka daje w `--autostart-state` kody 0, 24 i 2 | właściwa wartość pola; `--autostart` tylko po zmianie pola (to, czego tryb cichy nie pokaże: odbiór na UM760) | próba lokalna |
| E06-REQ-04 | wyzwalacz włączony i wyłączony | kod 0 i 24, zadanie bez zmian | test L1 na atrapie Harmonogramu |
| E06-REQ-12 | zaślepka daje kod 0 i kod 23 (plik, kontener, oba); z polem i bez; polskie litery w ścieżce | właściwe akapity w kolejności z tabeli; „są usunięte” tylko przy kodzie 0 | próba lokalna (wybór akapitów w logu); wygląd okna: odbiór na UM760 |
| E06-REQ-12 | zaślepka daje `dataRefused=1`; sam i z kontenerem; z polem i bez | akapit odmowy, żadnego folderu danych; akapit o kopii klucza bez ostatniego zdania | próba lokalna (wybór akapitów w logu) |
| E06-REQ-12 | puste pole; z `dataFolderDefault=1` i bez niego | zdanie o ponownej instalacji tylko z tym faktem | próba lokalna (wybór akapitów w logu) |
| E06-REQ-12 | kod 23 bez pliku wyniku; kod 23 z samym `dataFolder`; z polem i bez | tylko „Nie wiadomo, co zostało” | próba lokalna (wybór akapitów w logu) |
| E06-REQ-12 | kod 21, potem druga próba z kodem 0 | po 21: katalog i wpis zostają, tytuł „Odinstalowanie nie doszło do końca”, tylko „Odinstalowanie zatrzymane”; po 0: katalogu i wpisu nie ma | próba lokalna |
| E06-REQ-12 | kod 0 bez pliku wyniku, puste pole | sam tytuł, bez akapitu o folderze danych | próba lokalna (wybór akapitów w logu) |
| E06-REQ-09, E06-REQ-13 | stałe w Core i pliki dla Inno; klucze słowników | te same wartości; brak tekstu psuje build | testy L0 w bramce |
| E06-REQ-04, E06-REQ-09 | strony instalatora | układ i teksty jak w makiecie | to, czego tryb cichy nie pokaże: odbiór na UM760 |

Verify: próba lokalna jest zielona, a po niej nie zostaje folder, zadanie ani wpis testowy.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32, AD-26, AD-33)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#instalator
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#odinstalowanie
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-installer.html

## Notes

- Próba lokalna potrzebuje kompilatora z `inno.json`, więc stoi w skrypcie poza bramką. Bieg i wynik zapisz w planie.
- Sposób odczytu pola startu jest w AD-32, „Pole w instalatorze”.
- Miejsce zatrzymania w skrypcie Inno: `Abort` w `usUninstall` (AD-32, „Odinstalowanie”).
- `package.ps1` zmienia też `epic-osobne-repo-wydan`, a słowniki `Strings\` bilety 3.x i 4.x. Bilet scalany później dopasowuje się.
- Kontrola ponad kryteria (ryzyko `high`): przegląd, że testowe przełączniki (AppId, folder, zaślepki) nie działają w instalatorze z wydania.
