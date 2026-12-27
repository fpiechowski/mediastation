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

`tools/package.ps1` buduje `MediaStation-Setup.exe` z tą samą zawartością co zip. Skrypt Inno daje okno, rozpakowanie, wpis „Aplikacje”, cofnięcie i pytanie przy odinstalowaniu. Reguły MediaStation wykonują tryby z biletów 6.2 i 6.3. Sposób na pole wyboru daje spike 6.1. Bilet 6.5 publikuje ten plik i uruchamia pełną próbę.

## Requirements

- **E06-REQ-09 — Bez administratora:** instalator shall instalować bez praw administratora w `%LOCALAPPDATA%\Programs\MediaStation`.
- **E06-REQ-09 — Blokada:** IF Windows jest starszy niż 11 albo nie x64, THEN instalator shall zablokować instalację z powodem.
- **E06-REQ-09 (OKR-3) — Ostrzeżenia:** IF brakuje Edge albo Moonlight albo Moonlight jest starszy niż 6.2.0, THEN instalator shall pokazać tekst z linkiem i pozwolić iść dalej.
- **E06-REQ-09 — WebView2:** WHEN WebView2 Runtime nie ma, instalator shall uruchomić dołączony bootstrapper przed zmianą plików MediaStation i potem ponownie odczytać `pv`.
- **E06-REQ-09 — Porażka WebView2:** IF `pv` nadal nie ma, THEN instalator shall pokazać stronę zatrzymanej instalacji i niczego w MediaStation nie zmienić.
- **E06-REQ-02 — Nowsza wersja:** IF zainstalowana wersja jest nowsza, THEN instalator shall powiedzieć to na pierwszej stronie i skończyć bez zmian i bez zamykania MediaStation.
- **E06-REQ-04 — Pole startu:** instalator shall pokazać zaznaczone pole startu z Windows przy pierwszej instalacji, a przy naprawie obecną wartość.
- **E06-REQ-10 — Kolejność:** WHEN użytkownik naciśnie „Zainstaluj”, instalator shall wykonać kroki 0–6 z AD-32.
- **E06-REQ-10 — Zachowanie:** WHEN instalator naprawia albo aktualizuje, instalator shall zostawić `config\`, `data\` i `profiles\` bez zmian (INV-5).
- **E06-REQ-11 — Cofnięcie:** IF krok 3, 4 albo 5 się nie uda, THEN instalator shall usunąć nowy katalog, przywrócić `.old`, uruchomić stare zadanie i podać przyczynę.
- **E06-REQ-12 — Pytanie:** WHEN użytkownik odinstalowuje, okno shall pytać „Odinstalować MediaStation?” z pustym polem o dane i wywołać `--unregister` bieżącej wersji.
- **E06-REQ-12 — Koniec:** WHEN odinstalowanie się skończy, okno shall podać folder pozostawionych danych albo folder pliku, którego nie dało się usunąć.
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

- Unknown: Jaki tekst ma ostatnie okno odinstalowania dla kodu 23 bez folderu? Pisze go Sally w następnej partii UX; po dopisaniu do EXPERIENCE usuń to pole.
- Próba lokalna potrzebuje kompilatora z `inno.json`, więc stoi w skrypcie poza bramką. Bieg i wynik zapisz w planie.
- Przy naprawie pole startu potrzebuje obecnej wartości zadania. Bilet wybiera sposób odczytu bez nowej reguły w skrypcie Inno i zapisuje go w Notes.
- `package.ps1` zmienia też `epic-osobne-repo-wydan`, a słowniki `Strings\` bilety 3.x i 4.x. Bilet scalany później dopasowuje się.
- Kontrola ponad kryteria (ryzyko `high`): przegląd, że testowe przełączniki (AppId, folder, zaślepki) nie działają w instalatorze z wydania.
