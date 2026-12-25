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
refined: false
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
| OKR-3 | Czysty komputer | Po instalacji ekran „Coś nie gra w konfiguracji” | Na czystym Windows 11 instalator i kreator dają działający ekran główny, bez edycji pliku i bez PowerShell; ostrzeżenie o nieznanym wydawcy jest dozwolone | nie określono | nie określono | Próba na czystej instalacji | — (przed podziałem) |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | — (przed podziałem) |

## Invariants

- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Na czystym Windows 11 `MediaStation-Setup.exe` instaluje bez praw administratora i uruchamia aplikację bez ekranu błędu (OKR-3).
2. Brak Edge albo Moonlight daje ostrzeżenie z linkiem, a brak WebView2 Runtime instalator naprawia albo kończy komunikatem.
3. Naprawa i aktualizacja instalatorem zachowują ustawienia i logowania (INV-5).
4. Odinstalowanie pyta o dane i domyślnie je zostawia; po nim nie ma zadania ani skrótu.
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
