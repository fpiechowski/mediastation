---
name: MediaStation — hosty Moonlight i ustawienia
description: Delta wizualna do DESIGN.md z MVP. Dodaje ustawienia, kreator, kafelki komputerów, okładki gier i pole tekstowe. Paleta, font i fokus zostają z MVP.
status: final
created: 2026-12-23
updated: 2026-12-26
extends: ../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md
sources:
  - ../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md
  - ../scope-shell-moonlight-settings.md
colors:
  focus-ink-2: '#45494F'
typography:
  host-mark:
    fontFamily: Roboto Flex
    fontSize: 44px
    fontWeight: '650'
    letterSpacing: -0.01em
  row-label:
    fontFamily: Roboto Flex
    fontSize: 30px
    fontWeight: '500'
    lineHeight: 36px
  row-sub:
    fontFamily: Roboto Flex
    fontSize: 26px
    fontWeight: '400'
    lineHeight: 34px
rounded:
  cover: 14px
spacing:
  pane-left: 556px
  pane-width: 1252px
  page-width: 1696px
  section-list-width: 380px
  row-height: 96px
  row-gap: 12px
  slot-height: 96px
  cover-row-gap: 40px
components:
  settings-button:
    extends: '{components.update-button}'
    icon: settings
    label: 'Ustawienia'
    gapToUpdateButton: '{spacing.3}'
    gapToClock: '{spacing.5}'
    focused: '{components.focus-pill}'
  settings-frame:
    title: '{typography.section-title}'
    titleTop: '{spacing.bar-top}'
    contentTop: '{spacing.tabs-top}'
    sectionListLeft: '{spacing.gutter}'
    sectionListWidth: '{spacing.section-list-width}'
    paneLeft: '{spacing.pane-left}'
    paneWidth: '{spacing.pane-width}'
    pageWidth: '{spacing.page-width}'
    bottom: '{spacing.title-safe-y}'
  section-item:
    height: 72px
    padding: 0 28px
    radius: '{rounded.full}'
    gap: 18px
    iconSize: 28px
    typography: '{typography.tab}'
    textColor: '{colors.text-3}'
  section-item-active:
    background: '{colors.surface-2}'
    textColor: '{colors.text}'
  section-item-focused:
    style: '{components.focus-pill}'
  setting-row:
    height: '{spacing.row-height}'
    padding: 0 32px
    radius: '{rounded.card}'
    gap: '{spacing.row-gap}'
    background: '{colors.surface}'
    labelTypography: '{typography.row-label}'
    labelColor: '{colors.text}'
    subTypography: '{typography.row-sub}'
    subColor: '{colors.text-3}'
    valueTypography: '{typography.row-sub}'
    valueColor: '{colors.text-2}'
    iconSize: 28px
  setting-row-focused:
    background: '{colors.focus}'
    labelColor: '{colors.focus-ink}'
    subColor: '{colors.focus-ink-2}'
    valueColor: '{colors.focus-ink-2}'
    scale: 1
  setting-row-moving:
    style: '{components.setting-row-focused}'
    shadow: '{components.elevation-lift.shadow}'
    insetLeft: '{spacing.4}'
    icon: swap_vert
  setting-row-disabled:
    labelColor: '{colors.text-3}'
    chevron: none
  setting-group-label:
    height: 44px
    typography: '{typography.row-sub}'
    textColor: '{colors.text-3}'
  switch:
    width: 72px
    height: 40px
    radius: '{rounded.full}'
    offBorder: '3px solid {colors.text-3}'
    offKnob: '{colors.text-3}'
    onBackground: '{colors.text}'
    onKnob: '{colors.ground}'
    focusedOffBorder: '3px solid {colors.focus-ink-2}'
    focusedOnBackground: '{colors.focus-ink}'
    focusedOnKnob: '{colors.focus}'
  text-field:
    extends: '{components.setting-row}'
    background: '{colors.ground}'
    outline: '2px solid {colors.text-2}'
    caret: '3px {colors.text}'
  text-field-error:
    extends: '{components.text-field}'
    icon: error
    subColor: '{colors.text-2}'
  osk-extra-row:
    keyStyle: '{components.osk-key}'
    separator: '2px solid {colors.line}'
    keysAddress: '. / - : ? = & .pl .com (EN: .com .net)'
    keysName: "Aa - . '"
    caseKeyOn: 'tło {colors.text-2}, tekst {colors.focus-ink}'
  dialog:
    width: 880px
    padding: '{spacing.6}'
    radius: '{rounded.tile}'
    background: '{colors.surface}'
    backdrop: '{colors.scrim}'
    shadow: '{components.elevation-lift.shadow}'
    titleTypography: '{typography.card-title}'
    bodyTypography: '{typography.body}'
    bodyColor: '{colors.text-2}'
    buttonGap: '{spacing.2}'
    button: '{components.button}'
  wizard-frame:
    extends: '{components.settings-frame}'
    stepColor: '{colors.text-3}'
    headingTypography: '{typography.section-title}'
    bodyTypography: '{typography.body}'
    bodyColor: '{colors.text-2}'
    heroTypography: '{typography.tile-mark}'
  host-tile:
    extends: '{components.tile}'
    icon: computer
    iconSize: 64px
    iconColor: '{colors.text-2}'
    markTypography: '{typography.host-mark}'
    markMaxLines: 1
  host-tile-off:
    background: '{colors.surface-dim}'
    markColor: '{colors.text-3}'
    iconColor: '{colors.text-3}'
  chip-game-running:
    icon: play_arrow
    label: 'W grze'
  chip-host-off:
    icon: power_settings_new
    label: 'Wyłączony'
  chip-host-unpaired:
    icon: link_off
    label: 'Niesparowany'
  pinned-tile:
    extends: '{components.tile}'
    coverWidth: 230px
    coverHeight: '{components.tile.height}'
    titleTypography: '{typography.card-title}'
    titleMaxLines: 3
  cover-tile:
    width: 240px
    height: 320px
    radius: '{rounded.cover}'
    fallbackBackground: 'linear-gradient(160deg, {colors.tile-gradient-top}, {colors.surface} 70%)'
    fallbackTextColor: '{colors.tile-mark}'
    fallbackTypography: '{typography.tile-name}'
    nameTypography: '{typography.row-sub}'
    nameColor: '{colors.text-3}'
  cover-tile-focused:
    ring: '{components.focus-ring}'
    nameColor: '{colors.text}'
    nameShift: '{spacing.2}'
  cover-grid:
    columns: 6
    top: '{spacing.apps-top}'
    columnGap: '{spacing.tile-gap}'
    rowGap: '{spacing.cover-row-gap}'
  session-bar:
    top: '{spacing.tabs-top}'
    height: '{spacing.slot-height}'
    padding: 0 32px
    radius: '{rounded.card}'
    background: '{colors.surface}'
    icon: sports_esports
    typography: '{typography.row-label}'
    primary: '{components.button}'
    secondary: '{components.button-ghost}'
  learn-prompt:
    icon: remote_gen
    iconSize: 96px
    iconColor: '{colors.text-2}'
    titleTypography: '{typography.section-title}'
    functionTypography: '{typography.tile-mark}'
    bodyTypography: '{typography.body}'
    bodyColor: '{colors.text-2}'
  trial-countdown:
    titleTypography: '{typography.section-title}'
    counterTypography: '{typography.tile-mark}'
    bodyTypography: '{typography.body}'
    bodyColor: '{colors.text-2}'
  page-status:
    typography: '{typography.body}'
    textColor: '{colors.text-2}'
    top: 116px
    left: '{spacing.gutter}'
  pane-note:
    typography: '{typography.body}'
    textColor: '{colors.text-2}'
    padding: 0 32px
  save-status:
    extends: '{components.update-status}'
  config-error-actions:
    button: '{components.button}'
    gap: '{spacing.3}'
    restartTypography: '{typography.body}'
    restartColor: '{colors.text-2}'
---

## Brand & Style

Ten plik jest deltą do [DESIGN.md z MVP](../../initiative-mediastation-mvp/ux-mediastation/DESIGN.md). Kierunek wizualny zostaje: nowoczesny, estetyczny, ciemny, czysty. Token, którego nie ma tutaj, pochodzi z pliku MVP. Zachowanie opisuje [EXPERIENCE.md](EXPERIENCE.md).

Ustawienia mają wyglądać jak część tego samego telewizora, a nie jak panel administratora. Dlatego używają dużych wierszy, krótkich etykiet i tego samego białego fokusu. Makiety są ilustracją. **Gdy makieta różni się od `DESIGN.md` albo `EXPERIENCE.md`, obowiązują te dwa pliki.**

Instalator to wyjątek: jest zwykłym, jasnym oknem Windows ze standardowymi kontrolkami systemu. Tokeny z tego pliku go nie dotyczą. Ilustracja: [key-installer.html](mockups/key-installer.html).

## Colors

Dochodzi jeden kolor.

| Token | Hex | Rola | Kontrast |
|---|---|---|---|
| `focus-ink-2` | `#45494F` | Tekst drugorzędny i obrys wyłączonego przełącznika na białym wierszu z fokusem | 9.1:1 na `{colors.focus}` |

Nowe pary kolorów z MVP:

| Para | Kontrast |
|---|---|
| `{colors.text-3}` na `{colors.surface-dim}` (kafelek wyłączonego komputera) | 6.5:1 |
| `{colors.text-3}` na `{colors.surface}` (podpis wiersza, obrys przełącznika) | 6.2:1 |
| `{colors.text-2}` na `{colors.surface}` (wartość wiersza) | 9.6:1 |
| `{colors.tile-mark}` na `{colors.tile-gradient-top}` (tytuł bez okładki) | 11.2:1 |

`{colors.accent}` zostaje tylko dla małych wskaźników stanu. Przełącznik nie używa akcentu, bo na białym wierszu akcent ma za mały kontrast. Nadal nie ma koloru błędu: błąd to ikona i tekst.

## Typography

| Rola | Token | Użycie |
|---|---|---|
| Nazwa komputera | `{typography.host-mark}` | Kafelek komputera. Jedna linia; dłuższa nazwa kończy się wielokropkiem |
| Etykieta wiersza | `{typography.row-label}` | Ustawienia, kreator, pasek sesji |
| Podpis i wartość wiersza | `{typography.row-sub}` | Druga linia i prawa strona wiersza, nazwa pod okładką |

Tytuł każdego nowego ekranu ma `{typography.section-title}` i stoi w pasie nagłówka. Cyfry odliczania mają `font-variant-numeric: tabular-nums`. Minimum 24px z MVP obowiązuje dalej.

## Layout & Spacing

Scena ma 1920×1080 jednostek i skaluje się do okna (`EXPERIENCE.md` → [Foundation](EXPERIENCE.md#foundation)). Wszystkie wartości `px` w tym pliku to jednostki sceny, a nie piksele telewizora.

| Układ | Geometria |
|---|---|
| Nagłówek Home, prawa grupa | [Zaktualizuj] `{spacing.3}` [Ustawienia] `{spacing.5}` [zegar]. Przycisk ustawień nie zmienia miejsca, gdy pojawia się aktualizacja |
| Ustawienia i kreator | Lewa kolumna `{spacing.section-list-width}` od `{spacing.gutter}`; panel `{spacing.pane-width}` od `{spacing.pane-left}`; góra obu na `{spacing.tabs-top}` |
| Podstrona | Jeden panel `{spacing.page-width}` od `{spacing.gutter}` |
| Wiersze | `{spacing.row-height}` co `{spacing.row-gap}`. W panelu mieści się 8 wierszy, a z etykietami grup 6 albo 7. Lista przewija się tak, żeby wiersz z fokusem był cały w title-safe |
| Ekran komputera | Pasek `{spacing.slot-height}` na `{spacing.tabs-top}`, siatka okładek od `{spacing.apps-top}`, 6 kolumn. Drugi rząd widać bez nazw gier, więc widać, że lista idzie dalej. Rząd z fokusem i jego nazwy są zawsze całe w title-safe; pasek odjeżdża razem z siatką |
| Pole z klawiaturą | Górna krawędź OSK z rzędem znaków stoi na 610. Trzy wiersze formularza mieszczą się nad nią. Dalszy wiersz przewija się nad klawiaturę z odstępem `{spacing.row-gap}` |

Pasek sesji i podpowiedź o przypinaniu zajmują to samo miejsce (`{spacing.slot-height}`). Siatka okładek nie przesuwa się, gdy gra się zaczyna albo kończy.

## Elevation & Depth

Reguły z MVP zostają. Wiersz z fokusem to odwrócone wypełnienie bez skali i bez cienia. Dwa nowe miejsca z cieniem `{components.elevation-lift}`: podniesiony wiersz w zmianie kolejności i okno dialogu.

## Shapes

Dochodzi `{rounded.cover}` (14px) dla okładki gry. Wiersz ma `{rounded.card}`, dialog ma `{rounded.tile}`, a pozycja listy sekcji ma `{rounded.full}`.

## Components

Ikony pochodzą z zestawu Material Symbols Rounded, tak jak w MVP. Ikony w makietach są uproszczone.

| Komponent | Anatomia i wygląd | Stany wizualne |
|---|---|---|
| **Przycisk ustawień** (`settings-button`) | Pigułka jak `update-button`: ikona `settings` i etykieta. Zawsze widoczny | Fokus: `{components.focus-pill}`. [Makieta](mockups/key-settings-tiles.html), ekran 1 |
| **Rama ustawień** (`settings-frame`) | Tytuł, zegar, lista sekcji, panel | Aktywna sekcja z `{colors.surface-2}`, gdy fokus jest w panelu. [Makieta](mockups/key-settings-tiles.html), ekrany 2 i 3 |
| **Wiersz ustawienia** (`setting-row`) | Ikona (opcjonalna), etykieta, podpis (opcjonalny), wartość, przełącznik albo strzałka `chevron_right`. Strzałka mówi: OK otwiera następny ekran | Fokus: białe tło. Nieaktywny: etykieta `{colors.text-3}`, bez strzałki, powód w podpisie. Podniesiony: `setting-row-moving`, [makieta](mockups/key-settings-tiles.html), ekran 5 |
| **Przełącznik** (`switch`) | Pigułka 72×40 z gałką. Obok zawsze jest słowo („Włączone”) | Wyłączony: obrys i gałka z lewej. Włączony: pełne tło i gałka z prawej. Na białym wierszu kolory odwrócone |
| **Pole tekstowe** (`text-field`) | Wiersz, który stał się polem: tekst z karetką, a pod nim nazwa pola | Błąd: ikona `error` i tekst błędu w miejscu nazwy pola. Pole nie jest białe, bo jedyny fokus stoi na klawiszu. [Makieta](mockups/key-text-entry.html) |
| **Rząd znaków** (`osk-extra-row`) | Dodatkowy rząd nad literami w polach MediaStation: znaki adresu albo `Aa` i znaki nazwy | Klawisze jak `{components.osk-key}`. Włączone `Aa`: tło `{colors.text-2}` i wielkie litery na klawiszach |
| **Dialog** (`dialog`) | Pytanie, jedno zdanie skutku, przyciski jeden pod drugim | Fokus startowy stoi na bezpiecznej odpowiedzi, która jest pierwsza. [Makieta](mockups/key-moonlight-game.html), ekran 5 |
| **Rama kreatora** (`wizard-frame`) | Ta sama geometria co ustawienia. W lewej kolumnie zamiast listy sekcji: „Krok 1 z 4”, nagłówek, dwa zdania, [Dalej], [Wstecz] | [Makieta](mockups/key-wizard.html) |
| **Kafelek komputera** (`host-tile`) | Kafelek 544×306, ikona komputera, nazwa | Włączony: bez chipa. W grze, wyłączony, niesparowany: chip i linia. Wyłączony: ciemniejsze tło i szary znak. [Makieta](mockups/key-moonlight-game.html), ekrany 1 i 2 |
| **Przypięta gra** (`pinned-tile`) | Kafelek 544×306: okładka po lewej, tytuł po prawej | Stany cyklu życia jak kafelek aplikacji z MVP. [Makieta](mockups/key-moonlight-game.html), ekran 2 |
| **Okładka** (`cover-tile`) | 240×320, nazwa pod spodem w jednej linii z wielokropkiem | Bez okładki: gradient i tytuł gry na nim. Fokus: ring z MVP. [Makieta](mockups/key-moonlight-game.html), ekrany 3 i 4 |
| **Pasek sesji** (`session-bar`) | „Działa: <gra>”, [Wróć do gry], [Rozłącz] (tylko gdy gra jest w tle), [Zakończ grę] | Ikona pada, a nie kropka: kropka znaczy tylko „W tle”. Nieudany start: ikona `error`, tekst błędu, [Spróbuj ponownie], [Otwórz Moonlight]. Obraz w tle bez gry: ikona komputera z `host-tile`, „Obraz z tego komputera jest w tle”, [Wróć do obrazu], [Rozłącz] |
| **Krok nauki** (`learn-prompt`) | Środek ekranu: ikona pilota, „Naciśnij na pilocie”, nazwa funkcji, linia pomocy | Bez elementu z fokusem. [Makieta](mockups/key-settings-remote.html), ekrany 2 i 3 |
| **Próba** (`trial-countdown`) | Tytuł, instrukcja, liczba sekund, [Cofnij], [Zostaw] | Liczba zmienia się co sekundę, bez animacji. [Makieta](mockups/key-settings-remote.html), ekran 4 |
| **Linia stanu ekranu** (`page-status`) | Tekst pod tytułem ekranu komputera, z lewej | „Włączony · gry i aplikacje: 12”, „Odświeżam listę…”. To samo miejsce na podstronie „Program Windows” ma ostrzeżenie o programie administratora |
| **Zdanie pod wierszami** (`pane-note`) | Jedno albo dwa zdania w panelu, pod ostatnim wierszem | Kursor w formularzu strony WWW ([makieta](mockups/key-text-entry.html), ekran 2). Program administratora na stronie kafelka |
| **Linia zapisu** (`save-status`) | Tekst w miejscu `update-status` | „Zapisano” przez 3 s albo komunikat błędu |
| **Akcje błędu konfiguracji** (`config-error-actions`) | Dwa przyciski pod tekstem ekranu `config-error` z MVP | Fokus: `{components.focus-pill}`. Po OK zdanie o restarcie zastępuje oba przyciski, a reszta ekranu zostaje |

### Chipy i linie nowych kafelków

| Stan | Chip | Linia pod nazwą |
|---|---|---|
| Komputer: sprawdzam | — | „Sprawdzam…” |
| Komputer włączony, także z nieznanym stanem gry | — | „Włączony” |
| Komputer w grze | `chip-game-running` „W grze” | „Działa: <gra>” |
| Komputer wyłączony | `chip-host-off` „Wyłączony” | „Nie odpowiada w sieci domowej” |
| Komputer niesparowany | `chip-host-unpaired` „Niesparowany” | „Sparuj w oknie Moonlight” |
| Gra z MediaStation w tle | `chip-background-muted` z MVP | Komputer: `state-dot` i „W tle · <gra>”. Przypięta gra: linia z MVP „W tle · wyciszony”. Gdy gry na komputerze już nie ma, komputer też ma linię „W tle · wyciszony” |
| Czegoś brakuje w systemie | `chip-unavailable` z MVP | „Nie ma tego programu” / „Nie ma tego komputera w Moonlight” / „Zainstaluj Moonlight” / „Zainstaluj Microsoft Edge” |

Zerwane połączenie i nieudany start przypiętej gry używają `chip-failed` z MVP. Teksty EN: `EXPERIENCE.md` → [Voice and Tone](EXPERIENCE.md#voice-and-tone).

## Do's and Don'ts

| Do | Don't |
|---|---|
| Stan przełącznika pokazuj kształtem i słowem | Przełącznik rozróżniany tylko kolorem |
| Jeden biały element na ekranie: wiersz, przycisk, klawisz albo kafelek | Biały obrys pola tekstowego obok białego klawisza |
| Okładki i ikony w rozmiarze co najmniej 2× jednostek sceny, gdy źródło je ma | Rozciągać małą okładkę do rozmycia; wtedy lepszy jest tytuł na gradiencie |
| Nazwa programu albo strony jako znak na kafelku, gdy nie ma ikony | Pobierać z sieci logo serwisów bez zgody autora |
| Kursor widoczny na stronie WWW i przez 3 s po ruchu na ekranach MediaStation | Elementy, które działają tylko po najechaniu kursorem |
| Instalator ze standardowymi kontrolkami Windows | Ciemny motyw TV i własne przyciski w instalatorze |
