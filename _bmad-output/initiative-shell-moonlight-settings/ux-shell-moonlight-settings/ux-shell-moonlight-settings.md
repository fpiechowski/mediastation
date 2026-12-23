---
title: "UX: hosty Moonlight i ustawienia"
template: ux-system
version: 1.0.0
status: draft
created: 2026-12-23
updated: 2026-12-23
companions: [DESIGN.md, EXPERIENCE.md]
sources:
  - ../initiative-shell-moonlight-settings.md
  - ../scope-shell-moonlight-settings.md
  - ../brief-shell-moonlight-settings/brief-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md
  - ../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
  - ../../research-shell-moonlight-settings/research-shell-moonlight-settings.md
---

# UX: hosty Moonlight i ustawienia

## Table of Contents

- [Design brief and foundation](#design-brief-and-foundation) — zakres, źródła, co znaczy „delta”
- [Visual identity and tokens](#visual-identity-and-tokens) — co dochodzi do wyglądu MVP
- [Information architecture](#information-architecture) — ekrany i ich miejsce
- [Component and state patterns](#component-and-state-patterns) — komponenty, stany, błędy
- [Interaction and accessibility](#interaction-and-accessibility) — pilot, pad, klawiatura, teksty PL i EN
- [Key system flows](#key-system-flows) — J6–J13
- [Artifacts and handoffs](#artifacts-and-handoffs) — makiety, co dalej dla Winstona i Sofii
- [Open questions](#open-questions) — kto i kiedy rozstrzyga
- [Assumptions](#assumptions) — czego nikt jeszcze nie sprawdził

## Design brief and foundation

Ten dokument prowadzi do dwóch kontraktów UX [inicjatywy](../initiative-shell-moonlight-settings.md):

- [DESIGN.md](DESIGN.md): wygląd, tokeny, komponenty;
- [EXPERIENCE.md](EXPERIENCE.md): zachowanie, stany, teksty, przepływy.

Oba są deltą do UX z MVP ([DESIGN.md](../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md), [EXPERIENCE.md](../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md)). Obejmują CAP-1–CAP-5. Szczegóły pojedynczych ekranów należą do epik.

Jedna powierzchnia: telewizor oglądany z kanapy, sterowany pilotem, padem albo klawiaturą. Wyjątkiem jest instalator, który jest zwykłym oknem Windows. Podstawy i znaczenie słów „działa na telewizorze 4K”: [Foundation](EXPERIENCE.md#foundation).

## Visual identity and tokens

Paleta, font, fokus i siatka z MVP zostają. Dochodzi jeden kolor (`{colors.focus-ink-2}`), trzy style tekstu, promień okładki i komponenty ustawień, kreatora i Moonlight. Przełączniki i błędy nie używają koloru jako jedynego znaku. Całość: [DESIGN.md](DESIGN.md).

## Information architecture

Ekran główny dostaje przycisk „Ustawienia” i kafelki komputerów na zakładce Game. Ustawienia mają pięć sekcji i dwa panele. Kreator używa tych samych paneli. Tabela ekranów z wejściami, CAP i makietami: [Information Architecture](EXPERIENCE.md#information-architecture).

## Component and state patterns

- Komponenty: [wygląd](DESIGN.md#components) i [zachowanie](EXPERIENCE.md#component-patterns).
- Stany komputerów, list gier, brak Moonlight, brak Edge, zepsuta konfiguracja: [State Patterns](EXPERIENCE.md#state-patterns).
- Zapis bez przycisku „Zapisz”: [Zapis i zastosowanie zmian](EXPERIENCE.md#zapis-i-zastosowanie-zmian).

## Interaction and accessibility

- Mapa przycisków dla pilota, pada, klawiatury i myszy: [Interaction Primitives](EXPERIENCE.md#interaction-primitives).
- Pisanie z pilota: [Wpisywanie tekstu](EXPERIENCE.md#wpisywanie-tekstu).
- Ochrona przed utratą sterowania: [Nauka pilota](EXPERIENCE.md#nauka-pilota).
- Teksty po polsku i po angielsku: [Voice and Tone](EXPERIENCE.md#voice-and-tone).
- Czytelność i limity czasu: [Accessibility Floor](EXPERIENCE.md#accessibility-floor).

## Key system flows

| Przepływ | Kto | Spec |
|---|---|---|
| [J6 — Gra na dowolnym komputerze](EXPERIENCE.md#key-flows) | Autor | CAP-2, OKR-2 |
| J7 — Nowa aplikacja z kanapy | Autor | CAP-1, OKR-1 |
| J8 — Pierwszy wieczór | Nina, obca osoba z Moonlight | CAP-3, CAP-4, OKR-3, OKR-4 |
| J9 — Only Netflix | Tom, po angielsku, bez Moonlight | CAP-4, CAP-5, INV-3 |
| J10 — Zły przycisk | Autor | CAP-1 |
| J11 — Po aktualizacji | Eliza | OKR-5, INV-5 |
| J12 — Strona na telewizorze | Autor | CAP-1 |
| J13 — Oddaję komputer | Nina | CAP-3 |

## Artifacts and handoffs

Każda makieta ma ekrany 1920×1080 jeden pod drugim. Klawisz `L` przełącza język. Kontrakty wygrywają z makietą.

| Makieta | Co pokazuje |
|---|---|
| [key-settings-tiles.html](mockups/key-settings-tiles.html) | Nagłówek, ustawienia, strona kafelka, zmiana kolejności |
| [key-moonlight-game.html](mockups/key-moonlight-game.html) | Zakładka Game, ekran komputera, koniec gry, komputer wyłączony |
| [key-settings-remote.html](mockups/key-settings-remote.html) | Sekcja Pilot, nauka, próba |
| [key-text-entry.html](mockups/key-text-entry.html) | Pole adresu, klawiatura, błąd |
| [key-wizard.html](mockups/key-wizard.html) | Powitanie, kroki, koniec |
| [key-installer.html](mockups/key-installer.html) | Instalacja, koniec, odinstalowanie |

- **Winston:** 15 potrzeb H-1–H-15 w [Handoff do architektury](EXPERIENCE.md#handoff-do-architektury).
- **Sofia:** [Decyzje](EXPERIENCE.md#decyzje) UX-1–UX-18 i [Zmiany reguł z MVP](EXPERIENCE.md#zmiany-reguł-z-mvp). Rozstrzygają trzy punkty specu: znaczenie 4K (UX-1), dane przy odinstalowaniu (UX-3), logowanie w kreatorze i powitanie bez imienia (UX-4, UX-5).
- **Bez makiety**, opisane tekstem i istniejącymi komponentami: „Dodaj kafelek” z listą programów, sekcje Moonlight i Wersja, dialogi wyboru, ekran błędu konfiguracji. Makietę robi epika, gdy jej potrzebuje.

## Open questions

Sześć decyzji **czeka na użytkownika**. Kontrakty używają propozycji z briefu z Mary jako założeń roboczych.

| Decyzja | Założenie robocze |
|---|---|
| UX-3 | Odinstalowanie pyta, czy usunąć ustawienia i logowania, i domyślnie je zostawia |
| UX-4 | Kreator: język, imię, pilot, kafelki i Moonlight, który można pominąć. Logowanie do Netflixa przy pierwszym otwarciu |
| UX-5 | Puste imię daje powitanie bez imienia |
| UX-16 | Instalacja dla bieżącego konta Windows, bez praw administratora. Start z Windows domyślnie włączony, z możliwością wyłączenia |
| UX-17 | Kanał testowy widzi każdy, z ostrzeżeniem, że powrót nie cofa wersji |
| UX-18 | Najstarsza wersja Moonlight: 6.2.0 |

Pozostałe pytania:

| Pytanie | Właściciel | Kiedy |
|---|---|---|
| Jaki tekst licencji pokazuje instalator i sekcja Wersja? | Autor (otwarte w specie) | Przed publicznym wydaniem |
| Czy nazwy serwisów na kafelkach są dozwolone w publicznej aplikacji? | Autor (otwarte w specie) | Przed publicznym wydaniem |
| Co pokazuje wiersz „Do oceny” po angielsku? Filmweb jest polski | Sofia | Gdy powstaje epika tego wiersza |

## Assumptions

Nikt nie sprawdził tych punktów na maszynie. Pierwszy bilet, który ich dotyka, sprawdza je przed budową.

- [ASSUMPTION: Pilot z kursorem wysyła lewy klik, gdy użytkownik naciska OK przy widocznym kursorze.] Bez tego H-6 pomaga tylko osobie z myszą.
- [ASSUMPTION: Moonlight podaje komputery, stan pary i okładki tak, jak opisuje research.] Bez listy komputerów działa zapas z INV-4.
- [ASSUMPTION: Odczyt działającej gry nie wymaga pary z MediaStation.] Bez tego chip „W grze” pojawia się dopiero na ekranie komputera.
- [ASSUMPTION: Osiem funkcji wystarcza pilotom, które Windows widzi jako klawiaturę.]
- [ASSUMPTION: Restart ekranu mieści się w 5 s na komputerze klasy UM760.]
- [ASSUMPTION: Okładki z Moonlight mają proporcje bliskie 3:4 i rozmiar wystarczający na 4K.] Mniejsza okładka jest mniej ostra; układ się nie zmienia.
