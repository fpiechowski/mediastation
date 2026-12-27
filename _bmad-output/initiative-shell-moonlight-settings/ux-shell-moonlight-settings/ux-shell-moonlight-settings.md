---
title: "UX: hosty Moonlight i ustawienia"
template: ux-system
version: 1.0.0
status: final
created: 2026-12-23
updated: 2026-12-27
companions: [DESIGN.md, EXPERIENCE.md]
sources:
  - ../initiative-shell-moonlight-settings.md
  - ../scope-shell-moonlight-settings.md
  - ../brief-shell-moonlight-settings/brief-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md
  - ../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
  - ../../research-shell-moonlight-settings/research-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - ../tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji-retrospective.md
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
- Po architekturze (2026-12-24) doszły: [Nieznany stan gry](EXPERIENCE.md#nieznany-stan-gry), [Ekran błędu konfiguracji](EXPERIENCE.md#ekran-błędu-konfiguracji), wiersz „WebView2 Runtime” w [Instalatorze](EXPERIENCE.md#instalator) i ostrzeżenie o programie administratora w [Dodawaniu kafelka](EXPERIENCE.md#dodawanie-kafelka).
- Po epice ustawień (2026-12-25) doszły UX-24–UX-31: klik poza menu, fizyczna klawiatura w polu, teksty z biletów 1.7 i 1.8, fokus po przesuwaniu, miejsce wyniku zapisu, „Anuluj” w każdym dialogu z pytaniem, dialog znanego serwisu i wyjście z podstrony ([Decyzje](EXPERIENCE.md#decyzje)).
- Przed biletem 2.6 i biletami epiki Moonlight (2026-12-25) doszły UX-32–UX-40: lista programów w „Dodaj kafelek”, na stronie kafelka ([Dodawanie kafelka](EXPERIENCE.md#dodawanie-kafelka)) i w [sekcji Moonlight](EXPERIENCE.md#sekcja-moonlight), a także Wstecz po „Pokaż wbudowany kafelek”.
- Przed biletami 4.1, 4.3 i 4.4 (2026-12-26) doszły UX-41–UX-45: dialog „Przywróć standardowe przyciski” w [sekcji Pilot](EXPERIENCE.md#sekcja-pilot), koniec nauki jednej funkcji w [Nauce pilota](EXPERIENCE.md#nauka-pilota), oba wiersze [sekcji Wersja](EXPERIENCE.md#sekcja-wersja) w instalacji bez aktualizacji i wybór pierwszego przycisku na [ekranie błędu konfiguracji](EXPERIENCE.md#ekran-błędu-konfiguracji).
- Przed biletem 3.6 (2026-12-26) doszła UX-46: obraz z komputera w tle, gdy gry na nim już nie ma, w [zakładce Game](EXPERIENCE.md#zakładka-game), na [ekranie komputera](EXPERIENCE.md#ekran-komputera) i w [stanach kafelka komputera](EXPERIENCE.md#stany-kafelka-komputera).
- Przed biletem 3.6 (2026-12-27) doszła też UX-47: komunikat nieudanego startu, gdy na komputerze działa inna gra ([Uruchomienie, powrót i koniec gry](EXPERIENCE.md#uruchomienie-powrót-i-koniec-gry)).
- Przed biletem 6.4 (2026-12-27) doszła UX-48: teksty ostatniej strony, także gdy coś zostało na komputerze ([Odinstalowanie](EXPERIENCE.md#odinstalowanie)).
- Po bilecie 3.4 (2026-12-27) doszły UX-49 i tekst parowania po angielsku: [ekran komputera](EXPERIENCE.md#ekran-komputera), gdy okno Moonlight się nie otworzy.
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
| [J6 — Gra na dowolnym komputerze](EXPERIENCE.md#j6--gra-na-dowolnym-komputerze) | Autor | CAP-2, OKR-2 |
| [J7 — Nowa aplikacja z kanapy](EXPERIENCE.md#j7--nowa-aplikacja-z-kanapy) | Autor | CAP-1, OKR-1 |
| [J8 — Pierwszy wieczór](EXPERIENCE.md#j8--pierwszy-wieczór) | Nina, obca osoba z Moonlight | CAP-3, CAP-4, OKR-3, OKR-4 |
| [J9 — Tylko Netflix](EXPERIENCE.md#j9--tylko-netflix) | Tom, po angielsku, bez Moonlight | CAP-4, CAP-5, INV-3 |
| [J10 — Zły przycisk](EXPERIENCE.md#j10--zły-przycisk) | Autor | CAP-1 |
| [J11 — Po aktualizacji](EXPERIENCE.md#j11--po-aktualizacji) | Eliza | OKR-5, INV-5 |
| [J12 — Strona na telewizorze](EXPERIENCE.md#j12--strona-na-telewizorze) | Autor | CAP-1 |
| [J13 — Oddaję komputer](EXPERIENCE.md#j13--oddaję-komputer) | Nina | CAP-3 |

## Artifacts and handoffs

Każda makieta ma ekrany 1920×1080 jeden pod drugim. Klawisz `L` przełącza język. Kontrakty wygrywają z makietą.

| Makieta | Co pokazuje |
|---|---|
| [key-settings-tiles.html](mockups/key-settings-tiles.html) | Nagłówek, ustawienia, strona kafelka, zmiana kolejności |
| [key-moonlight-game.html](mockups/key-moonlight-game.html) | Zakładka Game, ekran komputera, koniec gry, komputer wyłączony |
| [key-settings-remote.html](mockups/key-settings-remote.html) | Sekcja Pilot, nauka, próba |
| [key-text-entry.html](mockups/key-text-entry.html) | Pole adresu, klawiatura, błąd |
| [key-wizard.html](mockups/key-wizard.html) | Powitanie, kroki, koniec |
| [key-installer.html](mockups/key-installer.html) | Instalacja, koniec, odinstalowanie, zatrzymana instalacja |

- **Winston:** 19 potrzeb H-1–H-19 w [Handoff do architektury](EXPERIENCE.md#handoff-do-architektury). Odpowiadają na nie AD-24 do AD-33.
- **Sofia:** [Decyzje](EXPERIENCE.md#decyzje) UX-1–UX-49 i [Zmiany reguł z MVP](EXPERIENCE.md#zmiany-reguł-z-mvp). Decyzje użytkownika to UX-1, UX-3, UX-4, UX-5, UX-16, UX-17 i UX-18. Pozostałe są `(auto)`.
- **Bez makiety**, opisane tekstem i istniejącymi komponentami: „Dodaj kafelek” z listą programów, sekcje Moonlight i Wersja, dialogi wyboru, ekran błędu konfiguracji. Makietę robi epika, gdy jej potrzebuje.

## Open questions

| Pytanie | Właściciel | Kiedy |
|---|---|---|
| Jaki tekst licencji pokazuje instalator i sekcja Wersja? | Autor (otwarte w specie) | Przed publicznym wydaniem |
| Czy nazwy serwisów na kafelkach są dozwolone w publicznej aplikacji? | Autor (otwarte w specie) | Przed publicznym wydaniem |
| Co pokazuje wiersz „Do oceny” po angielsku? Filmweb jest polski | Sofia | Gdy powstaje epika tego wiersza |
| Który program z listy jest obecnym programem Moonlight (UX-36)? Patrz AD-26 w [architekturze](../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md) | Winston | Przed biletem wiersza „Program Moonlight” |

## Assumptions

Nikt nie sprawdził tych punktów na maszynie. Pierwszy bilet, który ich dotyka, sprawdza je przed budową.

- [ASSUMPTION: Pilot z kursorem wysyła lewy klik, gdy użytkownik naciska OK przy widocznym kursorze.] Bez tego H-6 pomaga tylko osobie z myszą.
- [ASSUMPTION: Moonlight podaje komputery, stan pary i okładki tak, jak opisuje research.] Bez listy komputerów działa zapas z INV-4.
- [ASSUMPTION: Na Vibepollo MediaStation odczyta przez HTTPS, certyfikatem Moonlight, grę uruchomioną z tego urządzenia (AD-29).] Gry z innego urządzenia Vibepollo nie podaje. Spike 3.1 potwierdził połączenie w teście na loopbacku. Odpowiedź prawdziwego Vibepollo sprawdzi odbiór epiki, także przy cudzej grze. Do biletu 3.3 i po nieudanym odczycie obowiązuje [Nieznany stan gry](EXPERIENCE.md#nieznany-stan-gry).
- [ASSUMPTION: Osiem funkcji wystarcza pilotom, które Windows widzi jako klawiaturę.]
- [ASSUMPTION: Po przycisku na ekranie błędu konfiguracji pulpit widać około 3 s na komputerze klasy UM760.] Podstawa to czas startu z logów, ok. 2,7 s (AD-24).
- [ASSUMPTION: Nowe okno strony WWW da się otworzyć na pełnym ekranie, a okno programu ze Sklepu da się rozpoznać (AD-31).] Sprawdza to sonda kafelków. Bez tego lista programów nie ma programów ze Sklepu.
- [ASSUMPTION: Okładki z Moonlight mają proporcje bliskie 3:4 i rozmiar wystarczający na 4K.] Mniejsza okładka jest mniej ostra; układ się nie zmienia.
