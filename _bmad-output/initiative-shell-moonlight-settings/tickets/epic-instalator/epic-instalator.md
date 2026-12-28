---
type: epic
tracker_id: "MED-182"
remote: "nimbalyst://MED-182"
tracker_status: backlog
title: "MediaStation instaluje się i odinstalowuje graficznym instalatorem"
parent: initiative-shell-moonlight-settings
covers: [CAP-3]
okrs: [OKR-3, OKR-4]
invariants: [INV-5, INV-7, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-ustawienia-w-aplikacji]
refined: true
risk: high
---

# MediaStation instaluje się i odinstalowuje graficznym instalatorem

## Description

Cienki instalator Inno Setup i nowe tryby `MediaStation.exe` (AD-32): sprawdzenie Edge, Moonlight i WebView2 Runtime, naprawa i aktualizacja, cofnięcie po błędzie, odinstalowanie z wyborem danych, `MediaStation-Setup.exe` w wydaniu.

## Outcome

Obca osoba ma MediaStation na komputerze bez PowerShell i może ją usunąć.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-3 | Czysty komputer | Po instalacji ekran „Coś nie gra w konfiguracji” | Na czystym Windows 11 instalator i kreator dają działający ekran główny, bez edycji pliku i bez PowerShell; ostrzeżenie o nieznanym wydawcy jest dozwolone | nie określono | nie określono | Próba na czystej instalacji | 6.2, 6.4, 6.5 |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | 6.4 (oraz epic-dokumentacja-uzytkownika) |

## Requirements

- **E06-REQ-01 — Rejestracja:** WHEN MediaStation.exe dostaje `--register`, MediaStation shall utworzyć katalogi danych, zapisać `install.json`, dodać wpis „Aplikacje” i skrót w menu Start, a zadanie startowe zapisać na końcu, bez praw administratora.
- **E06-REQ-02 — Nowsza wersja:** IF na komputerze jest nowsza wersja, THEN instalator shall powiedzieć to i niczego nie zmienić ani nie zamknąć.
- **E06-REQ-03 — Zamykanie:** WHEN MediaStation.exe dostaje `--shutdown`, MediaStation shall skończyć supervisora i aplikację w 15 s, potem zabić tylko własne procesy z katalogu instalacji i zostawić uruchomione programy.
- **E06-REQ-04 — Start z Windows:** MediaStation shall zachować obecny wybór „start z Windows” przy naprawie i aktualizacji, włączyć go przy pierwszej instalacji i zmienić go tylko na życzenie użytkownika.
- **E06-REQ-05 — Wpis po aktualizacji:** WHEN nowa wersja jest pierwszy raz gotowa, MediaStation shall poprawić wersję i ścieżkę we wpisie „Aplikacje” i cel skrótu; IF to się nie uda, THEN start shall iść dalej.
- **E06-REQ-16 — Jedne reguły:** MediaStation shall instalować przez `tools/install.ps1` tymi samymi trybami co instalator.
- **E06-REQ-06 — Odinstalowanie:** WHEN MediaStation.exe dostaje `--unregister`, MediaStation shall zamknąć aplikację, jej okna Edge i Moonlight i usunąć zadanie, skrót, kontener klucza Moonlight, logi i `staging\`, a programów Windows nie zamykać.
- **E06-REQ-07 — Dane:** MediaStation shall przy odinstalowaniu zostawić `config\`, `data\` i `profiles\`; WHEN użytkownik wybierze usunięcie danych, shall usunąć tylko znane nazwy w data root i nie wchodzić w linki; IF data root to katalog dysku albo profil użytkownika, THEN shall niczego w nim nie usuwać, także bez tego wyboru.
- **E06-REQ-08 — Resztki:** IF pliku albo kontenera klucza nie da się usunąć, THEN MediaStation shall skończyć resztę pracy i zgłosić niepełne odinstalowanie, z folderem pliku, a dla kontenera bez folderu. IF odinstalowanie skończy tryb innym kodem niż 0 i 23, THEN shall się zatrzymać i zostawić program i wpis „Aplikacje”.
- **E06-REQ-09 (OKR-3) — Sprawdzenie komputera:** WHEN instalator startuje, instalator shall zablokować Windows inny niż 11 x64, ostrzec z linkiem o braku Edge albo Moonlight i o starym Moonlight, a brakujący WebView2 Runtime dodać przed zmianą plików MediaStation albo zatrzymać instalację z komunikatem.
- **E06-REQ-10 — Naprawa i aktualizacja:** WHEN instalator działa na istniejącej instalacji, instalator shall sam zamknąć MediaStation i zachować ustawienia, kafelki i logowania (INV-5).
- **E06-REQ-11 — Cofnięcie:** IF instalacja przerwie się po zamknięciu MediaStation, THEN instalator shall usunąć nowy katalog, przywrócić poprzedni, uruchomić poprzednią wersję i podać przyczynę.
- **E06-REQ-12 — Pytanie o dane:** WHEN użytkownik odinstalowuje MediaStation, okno shall zadać jedno pytanie z jednym pustym polem o usunięcie ustawień i zalogowań, a bez zaznaczenia podać na końcu folder z danymi.
- **E06-REQ-13 (OKR-4) — Języki:** Instalator i odinstalowanie shall mówić po polsku albo po angielsku według języka Windows, bez pytania, tekstami ze słowników Core.
- **E06-REQ-14 — Plik w wydaniu:** WHEN wydanie jest publikowane, workflow shall dodać `MediaStation-Setup.exe` obok zip i `.sha256`, a Updater shall dalej brać tylko zip.
- **E06-REQ-15 (OKR-3) — Próba na runnerze:** WHEN workflow wydania biegnie, próba shall przejść instalację, naprawę, błąd w środku, brak WebView2 z zawodzącym bootstrapperem i odinstalowanie z danymi i bez przed publikacją, a poza `GITHUB_ACTIONS` shall odmówić.

## Invariants

- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Na czystym Windows 11 `MediaStation-Setup.exe` instaluje bez praw administratora i uruchamia aplikację bez ekranu błędu (OKR-3).
2. Brak Edge albo Moonlight daje ostrzeżenie z linkiem, a brak WebView2 Runtime instalator naprawia albo kończy komunikatem.
3. Naprawa i aktualizacja instalatorem zachowują ustawienia i logowania (INV-5).
4. Odinstalowanie pyta o dane i domyślnie je zostawia; po nim nie ma zadania, skrótu ani kontenera `MediaStation.MoonlightClient` w magazynie kluczy Windows.
5. Pełna próba (instalacja, naprawa, błąd w środku, odinstalowanie) jest zielona na runnerze GitHub.
6. Instalator i odinstalowanie są po polsku i po angielsku według języka Windows, z tekstów ze słowników Core (AD-26, AD-32).

## Boundaries

- Non-goal: podpis kodu, MSIX, winget.
- Non-goal: instalowanie klienta Moonlight.
- Touch point: publikacja pliku w wydaniu; `release.yml` współdzieli z epic-osobne-repo-wydan.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Instalator, Odinstalowanie
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Pierwszy bilet: spike Inno Setup (kod wyjścia `Exec`, pole wyboru przy odinstalowaniu) na runnerze (AD-32).
- Zamknięte (2026-12-25 (auto), Sofia): Sally: instalator potrzebuje wiersza „WebView2 Runtime” (AD-32). Wiersz jest w UX (UX-21, EXPERIENCE, „Instalator”) i w AD-32.
- Open question: jaki tekst licencji i jakie informacje o cudzych bibliotekach? Epika proponuje tekst. Właściciel: autor. Termin: przed publicznym wydaniem.
- Open question: kim są 3 osoby do próby instalacji? Właściciel: autor. Termin: przed odbiorem instalatora.
- `release.yml` zmienia też epic-osobne-repo-wydan. To nie jest `after`: instalator nie czeka na kroki użytkownika, a bilet scalany później dopasowuje się do wcześniejszego.
- Decision (2026-12-26 (auto), Winston, AD-29; zapisane 2026-12-27 (auto), Sofia): `--unregister` usuwa kontener klucza klienta Moonlight `MediaStation.MoonlightClient` po `--shutdown`, także bez `--delete-data`. Woła funkcję sprzątania z biletu 3.3 (już na `master`, 50400e49). Błąd daje kod 23, a ostatnie okno nie podaje folderu `%APPDATA%\Microsoft\Crypto\Keys`, bo leżą w nim klucze innych programów. Zamyka to DW-611 (bilet 6.3).
- Decision (2026-12-27 (auto), Sofia): refinement bez osobnego PRD. Reguły dają AD-32, AD-29, spec i UX. Otwarte pytania o licencję i o 3 osoby nie blokują budowy.
- Decision (2026-12-27 (auto), Sofia): pięć biletów. 6.1 spike, 6.2 tryby instalacji (DW-597), 6.3 odinstalowanie (DW-611), 6.4 instalator, 6.5 wydanie i próba. 6.3 stoi po 6.2 (`--shutdown`), 6.4 po 6.1, 6.2 i 6.3, a 6.5 po 6.4.
- Decision (2026-12-27 (auto), Sofia): żaden bilet nie czeka na push. Spike odpowiada na ALDER próbnym instalatorem z zaślepką, a runner potwierdza to w próbie z biletu 6.5.
- Decision (2026-12-27 (auto), Sofia): na ALDER wolno uruchomić w trybie cichym tylko próbny instalator z zaślepką zamiast MediaStation, z osobnym AppId, folderem w `%TEMP%` i osobnym zadaniem. Nie otwiera okna i nie dotyka prawdziwej instalacji. Testy, które potrzebują kompilatora Inno, stoją w skrypcie poza bramką; bramka ma tylko testy bez kompilatora.
- Decision (2026-12-27 (auto), Sofia): obok `release.yml` jest ręczny workflow `installer-trial` (`workflow_dispatch`) z tym samym skryptem próby. Dzięki temu dowód na runnerze nie wymaga tagu ani publikacji. Artefakt biegu to `MediaStation-Setup.exe` do odbioru na UM760.
- Czekanie na użytkownika 1 (nie stoi przed żadnym biletem; stoi przed zamknięciem epiki, „Done when” 5). Po scaleniu biletu 6.5: wyślij `master` na GitHub (`git push origin master`). W repo z kodem otwórz Actions, wybierz `installer-trial`, kliknij „Run workflow” na `master`. Podaj sesji Epic Lead link do biegu. Bieg zużywa minuty CI prywatnego repo.
- Czekanie na użytkownika 2 (odbiór epiki na UM760). Pobierz `MediaStation-Setup.exe` z artefaktu tego biegu (artefakt jest dostępny 7 dni) i zainstaluj, napraw i odinstaluj na UM760, a „Done when” 1 sprawdź na czystym Windows 11.
- Czekanie na użytkownika 3 (przed publicznym wydaniem, nie przed biletem). Daj tekst licencji albo zdecyduj, że strony licencji nie ma. Tag `v<semver>` tworzy tylko użytkownik.
- Zamknięte (2026-12-27 (auto), Sally): teksty ostatniej strony odinstalowania dla każdego kodu są w EXPERIENCE, „Odinstalowanie” (UX-48).
- Decision (2026-12-27 (auto), Initiative Lead): 6.1 rusza teraz. Po próbie na ALDER jest czysto. Kompilator Inno Setup pochodzi tylko z oficjalnego źródła, ma sprawdzoną sumę albo podpis i w miarę możliwości nie instaluje się na stałe. Plan zapisuje, co zostało na maszynie.
- Decision (2026-12-27 (auto), Initiative Lead): 6.2 rusza, gdy 4.4 jest na `master`, po uzgodnieniu z Epic Leadem epiki 4; przy kolizji 4.1 ma pierwszeństwo. 6.4 czeka na tekst Sally i na uzupełnienie AD-32 przez Winstona. 6.5 rusza po scaleniu 5.2.
- Decision (2026-12-27 (auto), Initiative Lead): bazą pomiaru bramki epiki jest czas najbliższej zielonej bramki scalenia na `master`, bez osobnego biegu.
- Decision (2026-12-27 (auto), Initiative Lead; zapisane przez Sofię): bilety 6.3–6.5 idą za AD-32 i UX-48. Fakty dla ostatniego okna idą przez `--result-file`, odmowa obowiązuje także bez `--delete-data`, pole startu czyta `--autostart-state` (kod 24, bilet 6.4), a kod inny niż 0 i 23 zatrzymuje odinstalowanie. Bilet 6.2 bez zmian.
- Czas bramki, baza przed pierwszym scaleniem epiki (2026-12-27, ALDER): bramka scalenia 3.4 (`0e4d6b81`), 2516 s kroków, `DOTNET-SDK version=10.0.402`, `GATE PASS`. Wartość `__COMPAT_LAYER` tego biegu nie jest zapisana.
- Decision (2026-12-27 (auto), Epic Lead): 6.5 ma `after` 5.4 (MED-236, dwa joby w `release.yml`), bo oba bilety zmieniają `release.yml`.
- Wspólne pliki w epice: 6.2, 6.3 i 6.4 zmieniają `CliArgs.cs`, `ExitCode.cs` i `Setup/`, więc idą po kolei. 6.1 i 6.2 mogą iść obok siebie.
- Wspólne pliki z innymi epikami: 6.5 zmienia `release.yml`, `publish-release.ps1` i testy workflowów, jak bilety 5.1 i 5.2; buduj go po scaleniu 5.2 albo scal `master` przed handoffem. 6.4 zmienia `package.ps1` i słowniki `Strings\`; słowniki zmieniają też bilety 3.x i 4.x. 6.2 zmienia supervisora, `ExitCode.cs`, `CompositionRoot.cs` i kod po aktualizacji, jak bilety 4.1, 4.2 i 4.4. 6.3 zamyka klienta Moonlight i profile Edge, które zmieniają bilety 3.6 i 3.12. Konflikt rozwiązuje bilet scalany później.
- 6.1 (2026-12-28, scalone `ece53606`): Inno Setup 7.1.1 oddaje z `Exec` kody 0 i 20–23 i przyjmuje pole wyboru przy odinstalowaniu; 6.4 buduje pole w oknie Inno (auto). Próba Abort była pozytywna, więc AD-32 nie zmienia się. Próba była tylko cicha, okna nikt nie widział. Po próbach na ALDER jest czysto. Kompilator daje `tools/installer/get-inno.ps1`.
- note 6.2 (2026-12-28, z 6.1): wpis „Aplikacje” po aktualizacji: `--register` i App nie zmieniają `UninstallString` ani `QuietUninstallString`, które zapisał instalator. Właścicielem `UninstallString` jest instalator. `--unregister --ask` nie jest potrzebne.
- note 6.4 (2026-12-28, z 6.1): przepis i pułapka drugiego pytania są w Notes biletu 6.1. Przed kodem trybu sprawdź Boolean z `Exec` (False = błąd Windows, a błąd 23 wygląda jak UnregisterIncomplete). Przypadki „exe nie da się uruchomić” i „brak exe” (AD-32) sprawdza 6.4.
- note 6.5 (2026-12-28, z 6.1): próba ma krok `uninstall-window`. Czeka na koniec `_unins.tmp`, a nie na `unins000.exe`, i czyta kod trybu z logu.
- Decision (2026-12-28 (auto), Epic Lead): `tickets.py status` pokazuje `undeclared_after` dla 6.5 → 5.4. Epika nie dostaje `after: epic-osobne-repo-wydan`, bo to wstrzymałoby wszystkie jej bilety do końca tamtej epiki, która czeka na kroki użytkownika. Wystarcza `after` biletu 6.5.
- note 6.4 (2026-12-28, z 6.2): AppId w Inno to `MediaStation`, bo `--register` pisze klucz `Uninstall\MediaStation_is1`. `--register` nie pisze `UninstallString`; wartość daje Inno. Przy naprawie instalacji z własnym katalogiem danych podaj `--data-root` z obecnego `install.json`.
- Luki w AD-32 po 6.2 (2026-12-28, dla Winstona): kod nieudanego `--launch` (dziś 1), event zamknięcia jest jeden na sesję Windows (DW-649), `--register --check` nie pisze logu, naprawa bez `--data-root` usuwa `dataRoot`, włączanie całego zadania w Harmonogramie (DW-650).
