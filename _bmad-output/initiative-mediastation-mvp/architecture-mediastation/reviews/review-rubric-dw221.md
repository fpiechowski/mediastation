---
title: 'Review: aktualizacja spine MediaStation MVP 2026-11-13, DW-221 (panel OSK w WPF, wyjątek AD-2) (rubric)'
target: ../architecture-mediastation.md
driver: 'ancient-crater (gałąź ticket/8.1-…, commit 47ea347): plan spike''a 8.1 (Implementation Notes, tabela M1–M6, „Ustalenia dla budowy”), deferred-work.md DW-220, DW-221, DW-222, probes/osk-overlay-results-local.json, tools/osk-overlay-probe/OverlayWindow.cs'
date: 2026-11-13
machine: 'UM760 (host MEDIASTATION, board F7BSI, model EliteMini Series)'
lenses: [rubric-walker]
scope: 'niezatwierdzony git diff spine: AD-2 Rule (punkt „Wyjątek”), AD-9 Prevents i punkt „Panel OSK w WPF”, komentarz Structural Seed, wiersz tabeli zakresu, wiersz Deferred „Toast z QR”, otwarte pytanie „Nakładka nad pełnoekranowym Edge”, wpisy .memlog.md z 2026-11-13'
---

# Review: DW-221, panel OSK w WPF (rubric)

Maszyna: review powstał na **UM760** (`MEDIASTATION` / `F7BSI` / `EliteMini Series`). Tylko odczyt: bez uruchamiania aplikacji, Edge, `tools/check-*` i bez konta Netflix. Jedyny zapisany plik to ten review. Numery linii dotyczą `architecture-mediastation.md` w drzewie roboczym.

**Werdykt: przyjąć po poprawkach.** Brak findings critical; 3 high, 6 medium, 7 low.

Sama decyzja ma oparcie w pomiarze. WPF przeszedł M1–M4 i M6. WebView2 (`CoreWebView2Controller` w HWND nakładki) odpadł na M2, M4 i M6(a) przez aktywację okna nakładki. Wyjątek jest wąski i nazwany w obu AD. Liczby w `.memlog.md` zgadzają się z planem i z `osk-overlay-results-local.json`: ciepłe pokazanie WPF mediana 4,1 ms, 140,6 MB; WebView2 343,9 MB w 7 procesach (prototyp i 6 `msedgewebview2`), start 2413 ms, `WM_ACTIVATE` 1 i `WM_SETFOCUS` 1, Edge 157.0.4341.46, 3840×2160 przy 200%, UM760. Spine jawnie podaje dwie rzeczy, których nie mierzono: okno warstwowe i pole Netflixa.

Luki są w tym, jak nowe reguły wiążą wpisy 8.4–8.7:

- **H1.** Spine wiąże „konfigurację zmierzoną w 8.1”, ale zmierzona ścieżka pokazania (WPF `Show()` w wątku okna) nie da się pogodzić z AD-15 (pokazuje WindowManager, na własnym wątku, asynchronicznie). Wpis 8.4 musi więc od niej odstąpić albo złamać AD-15, a żaden wpis nie planuje ponownego pomiaru.
- **H2.** Spine nie mówi, skąd panel WPF bierze kursor i klik. Spike użył zdarzeń myszy WPF, DW-220 zakłada `pt` z hooka InputHub, a AD-8 mówi, że OSK konsumuje „wyłącznie Actions”. Wpisy 8.4 i 8.6 mogą zbudować dwie drogi zatwierdzania kliku.
- **H3.** Reguła „Okno się nie aktywuje” nie ma egzekucji w produkcie. Kontrola 8.4 sprawdza foreground i fokus DOM, a przy WebView2 oba też zostały bez zmian. Błąd, który zdecydował o technice, przejdzie więc przez wszystkie kontrole.

## Podsumowanie findings

| # | Severity | Miejsce | Finding | Fix (skrót) |
| --- | --- | --- | --- | --- |
| H1 | high | AD-9 l. 352, 354 × AD-15 l. 568 | Zmierzona ścieżka pokazania (`Show()` WPF + `SetWindowPos` w wątku okna) wyklucza się z „WindowManager to jedyny kod…” i z asynchronicznym `IWindowApi`; schowanie nieopisane; AD-9 `Binds` bez WindowManagera | Punkt „Pokazanie i schowanie”: WindowManager, dokładne flagi, `SWP_ASYNCWINDOWPOS`, bez `SW_SHOW`, bez `Show()`/`Hide()` WPF; 8.4 mierzy M1/M2 w produkcie; WindowManager do `Binds` |
| H2 | high | AD-9 l. 355, 369 × AD-8 l. 338 | Źródło kursora i kliku w panelu WPF nieustalone (zdarzenia WPF ze spike'a vs `pt` hooka z DW-220); sprzeczność z „OSK konsumują wyłącznie Actions” | Punkt „Wskaźnik”: komunikaty myszy okna OSK → model panelu; `pt` hooka tylko do bramki kliku poza `clipHwnd`; wyjątek dopisany w AD-8 |
| H3 | high | AD-9 l. 353–355 | Brak egzekucji „nie aktywuje się” / „bez WebView2 i `HwndHost`” / `Focusable=false`; kontrola 8.4 nie widzi błędu, który odrzucił WebView2 | Liczniki `WM_ACTIVATE`/`WM_NCACTIVATE`/`WM_SETFOCUS` okna OSK w logu (`warn`), `check-osk-netflix.ps1` wymaga zera; test literałów w plikach okna OSK |
| M1 | medium | AD-9 l. 355 × Consistency „Testy kodu App” l. 641 | „Fokus … to stan panelu” bez miejsca; „testy panelu” 8.4–8.6 zmieniły znaczenie z Vitest na xunit, a Core.Tests jest `net10.0` bez WPF | Model panelu w pliku bez WPF/Win32, linkowany do Core.Tests; widok WPF tylko rysuje |
| M2 | medium | AD-9 l. 353 | Zakaz obejmuje WebView2 i `HwndHost`, ale nie `Popup`/`ToolTip`/`ContextMenu`/`Owner` (własne HWND bez zmierzonej konfiguracji); wpis 8.5 (rząd wariantów) ma naturalną pokusę `Popup` | Jedno okno najwyższego poziomu bez właściciela i bez okien pomocniczych; „123” i rząd wariantów to stan treści; region od nowa przy zmianie rozmiaru |
| M3 | medium | AD-9 l. 357 | Font obejmuje tylko Roboto Flex; ikony klawiszy specjalnych (`check` w 8.4, `backspace`, `space_bar` w 8.5) to Material Symbols Rounded z `@fontsource` (woff2), którego WPF nie załaduje | Ta sama reguła dla Material Symbols Rounded (statyczna instancja 400, Apache 2.0, glify po kodzie, nie ligaturze) |
| M4 | medium | AD-9 l. 356 | Słownik tokenów: kolory 8-cyfrowe CSS `#RRGGBBAA` vs XAML `#AARRGGBB`; brak mapowania px → DIP i px fizycznych regionu; „bez literałów” bez mechanizmu | Lista tokenów OSK, reguła kolejności bajtów w teście, 1 px = 1 DIP, region z `GetDpiForWindow`, test literałów |
| M5 | medium | AD-9 l. 352, 357 | Nagłówek „konfiguracja … zmierzona” obejmuje wygląd i font, których 8.1 nie mierzył (prototyp rysował Segoe UI); „wagi, których używa OSK” i „wycina budowa” niejednoznaczne; WPF po cichu wraca do fontu systemowego | Rozdzielić zmierzone i niezmierzone; jedna instancja `wght` 500 `opsz` 32, wycięta raz i zatwierdzona; log rozwiązanej rodziny, kontrola 8.4 jej wymaga |
| M6 | medium | `.memlog.md` (decyzja 2, ostatnie zdanie) × Consistency l. 648 | Polecenie dla ponownej budowy 8.1 (zastąpić „decyzja czeka na architekturę” i „Winston wybiera…”) jest tylko w memlogu; DW-221 nie istnieje na master i po scaleniu 8.1 wejdzie jako `open` | Zapisać decyzję i zdania do zastąpienia w `description` wpisu 8.1 (A5) albo w `Open` handoffu; `Update` i status DW-221 |
| L1 | low | AD-2 l. 97; AD-9 l. 353; otwarte pytanie l. 750 | Powód uogólnia pomiar: mierzono tylko `CoreWebView2Controller` (okno potomne), `HwndHost` nie mierzono, pole mierzono na stronie lokalnej | Zawęzić powód albo usunąć uzasadnienie (styl spine'u); dopisać „strona lokalna, DW-222” |
| L2 | low | Deferred l. 735 × AD-2 l. 97 | „Technika rysowania to poprawka AD-2” sugeruje, że każda technika toastu wymaga poprawki, a AD-2 już ustala WebView2 | „Rysuje go WebView2 (AD-2); WPF tylko po własnym wyjątku AD-2” |
| L3 | low | Design Paradigm l. 39 | Wiersz Shell: „host WPF + WebView2, UI w React” nie zna UI w WPF | Dopisać „; panel OSK w WPF (AD-2, AD-9)” |
| L4 | low | AD-9 l. 352 | Zmierzona konfiguracja obejmowała proces bez manifestu DPI (`SYSTEM_AWARE`), a spine tego nie nazywa; 8.6 (DW-11) może dodać manifest per-monitor | Dopisać tryb DPI do konfiguracji; zmiana w 8.6 mierzy M1, M4, M5 na oknie produktu |
| L5 | low | Structural Seed l. 682 | Brak miejsca na słownik XAML, TTF, licencje i model panelu | `Shell/Osk/` z nazwami plików |
| L6 | low | `.memlog.md` decyzja 1: „WPF M1-M6 tak” | `selection.verdict.wpf.points.M5 = false` (DW-220) | „M1–M4 i M6 tak; M5 rozbieżny `pt` hooka (DW-220)” |
| L7 | low | `.memlog.md` assumption: „pomiar 8.1 nie pokazał zależności od niego dla WPF” | Prototyp był osobnym procesem bez shella i WebView2 w wątku UI; wątku współdzielonego nie mierzono | „Pomiar 8.1 nie obejmował wątku współdzielonego z shellem” |

## Findings

### H1 (high). Zmierzona ścieżka pokazania nie da się pogodzić z AD-15

**Tekst:**
- AD-9 l. 352: „Konfiguracja okna jest ta, którą spike 8.1 zmierzył nad Edge w `--kiosk` (ran on UM760). Odstępstwo od niej wymaga nowego pomiaru tych samych punktów”.
- AD-9 l. 354: „a każde pokazanie idzie przez `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)`”.
- AD-15 l. 568: „**WindowManager to jedyny kod**, który zmienia widoczność, Z-order i foreground dowolnego okna, w tym shella i OSK”.

**Problem:**
- **Zmierzona ścieżka.** Prototyp (`OverlayWindow.ShowPanel`, l. 256–257) woła w wątku okna WPF `Show()`, który przy `ShowActivated=false` pokazuje okno bez aktywacji. Potem woła `SetWindowPos(HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_SHOWWINDOW)`. Schowanie to `Hide()` WPF.
- **Produkt.** Wpis 8.4 każe pokazywać i chować WindowManagerowi („WindowManager pokazuje je i chowa (AD-15)”). WindowManager działa na własnym wątku i przez `IWindowApi`, gdzie operacje na oknach są asynchroniczne (`ShowWindowAsync`, `SWP_ASYNCWINDOWPOS`), „żeby zawieszone okno nie blokowało wątku WindowManagera” (`IWindowApi.cs:21-24`). Z tego wątku nie da się zawołać `Show()` WPF, bo WPF wiąże okno z wątkiem. Zostają dwie drogi:
  - `Dispatcher.Invoke` do wątku UI. Synchronicznie blokuje WindowManagera przy zawieszonym UI, a AD-2 mówi „Zawieszony UI nie może blokować Home”.
  - Win32 z innego wątku. Tego nie mierzono, a WPF nie wie wtedy, że okno jest widoczne (`IsVisible`).
- **Pułapka w istniejącym kodzie.** `WindowShow.Show` to `SW_SHOW`, które aktywuje okno.
- **Skutki.** Spine nie mówi, kto pokazuje, na jakim wątku i jakimi flagami. Nie mówi też nic o schowaniu, a z niego korzysta wpis 8 (zamknięcie przy każdym wyjściu). Wpis 8.4 musi więc odejść od zmierzonej ścieżki, co według l. 352 wymaga nowego pomiaru, którego nie planuje żaden wpis, albo złamać AD-15. Wpis 8.6 („aktywacja okna” przy liczeniu clipu) i wpis 8 budują na tym, co wybierze 8.4. AD-9 `Binds` (l. 348) nie wymienia WindowManagera, choć nowa reguła go wiąże.

**Fix:** dopisać pod „Panel OSK w WPF” punkt (i WindowManager do `Binds` AD-9):

> Pokazanie i schowanie wykonuje WindowManager (AD-15) na swoim wątku, asynchronicznie jak dla innych okien. Pokazanie to `SetWindowPos(HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_SHOWWINDOW|SWP_ASYNCWINDOWPOS)`, a schowanie to `ShowWindowAsync(SW_HIDE)`. Na oknie OSK nigdy nie ma `SW_SHOW`, `SW_RESTORE` ani `SetForegroundWindow`. Okno OSK tworzy uchwyt bez pokazania (`WindowInteropHelper.EnsureHandle`) i nie woła `Show()` ani `Hide()` WPF. To odstępstwo od ścieżki 8.1 (`Show()` w wątku okna), więc wpis 8.4 mierzy M1 i M2 z licznikami aktywacji (H3) na oknie produktu.

Gdy Winston woli zmierzoną ścieżkę: WindowManager zleca `Dispatcher.BeginInvoke` (nigdy `Invoke`) z `Show()` i `SetWindowPos` jak w prototypie, a wynik Commandu raportuje po wykonaniu. Ta wersja też musi trafić do Rule.

### H2 (high). Skąd panel WPF bierze kursor i klik

**Tekst:**
- AD-9 l. 355: „Żaden element panelu nie bierze fokusu klawiatury WPF (`Focusable=false`, bez `Button` i innych kontrolek z fokusem). Fokus klawisza OSK (`focus-pill`) to stan panelu, a nie fokus WPF.”
- AD-9 l. 369: „Pointer w `osk` przenosi fokus OSK na klawisz pod kursorem, a OK albo klik zatwierdza (AD-8).”
- AD-8 l. 338: „Shell UI i OSK konsumują **wyłącznie** Actions z core.”

**Problem:**
- **Co zmierzono.** M4 dla WPF zmierzono na własnych zdarzeniach myszy okna: `MouseEnter` i `MouseLeftButtonDown` na `Border` (`OverlayWindow.cs:161-182`, plan „Ustalenia dla budowy”, punkt 1). Z nich 8 hoverów i 3 kliki przy zerowych licznikach aktywacji.
- **Druga droga.** DW-220 (owner 8.6) zakłada, że pozycję dla „fokusu pod kursorem” daje InputHub z `pt` hooka. Akurat ta wartość rozjeżdża się z kursorem przy clipie.
- **Brak decyzji.** Nowa reguła ustala fokus klawiatury, ale nie wskaźnik. Wpis 8.4 może przenieść ze spike'a `MouseLeftButtonDown`, które zatwierdza klik, a wpis 8.6 zbudować fokus i klik z InputHub. Wtedy klik zatwierdzi dwa razy albo będą dwa źródła „klawisza pod kursorem”.
- **Sprzeczność.** Każda z tych dróg łamie l. 338, bo zdarzenie myszy WPF nie jest Action. Spine nie nazywa tego wyjątku.

**Fix:** dopisać pod „Panel OSK w WPF”:

> Wskaźnik: fokus pod kursorem i klik bierze okno OSK z własnych komunikatów myszy WPF (ruch i lewy przycisk w oknie, zmierzone w 8.1, M4), przeliczonych przez model panelu (M1) na klawisz. InputHub nie przekazuje OSK pozycji kursora. `pt` hooka służy tylko połknięciu kliknięcia poza `clipHwnd` (AD-8).

W AD-8 l. 338 dopisać: „poza wskaźnikiem w trybie `osk` (AD-9)”. DW-220 zawęża się wtedy do bramki kliku poza oknem.

### H3 (high). „Okno się nie aktywuje” nie ma egzekucji, a kontrole nie widzą tego błędu

**Tekst:** AD-9 l. 353 „W oknie OSK nie ma WebView2 ani `HwndHost`.”, l. 354 „Okno się nie aktywuje: …”, l. 355 „`Focusable=false`, bez `Button`…”.

**Problem:**
- **WebView2 odpadł tylko na licznikach.** Według planu 8.1 (M2, M6) foreground root = Edge, `document.hasFocus()` i `activeElement` pola zostały bez zmian także przy WebView2. Odrzuciły go wyłącznie liczniki `WM_ACTIVATE`/`WM_SETFOCUS` okna nakładki.
- **Kontrole tego nie sprawdzają.** Kontrola wpisu 8.4 (`tools/check-osk-netflix.ps1`) sprawdza „foreground i fokus DOM zostają w polu”, a wpisy 8.5 i 8.6 ją rozszerzają. Regresja do aktywacji przejdzie wszystkie te kontrole. Może ją dać `HwndHost` albo `Popup` w 8.5, `SW_SHOW` w 8.4 albo `Keyboard.Focus` na elemencie.
- **Brak strażnika.** Reguły l. 353–355 nie mają testu ani wpisu logu. Spine ma na to wzór: literał pilnowany testem w `BrowserHost.Transport.cs` i `BrowserHost.TrustedKeys.cs` (AD-1).
- **Ponowny pomiar nie dotyczy produktu.** „Nowy pomiar tych samych punktów” (l. 352) mierzy runnerem 8.1 okno prototypu, a nie okno produktu.

**Fix:** dopisać pod „Panel OSK w WPF”:

> Okno OSK liczy `WM_ACTIVATE` (`wParam` ≠ `WA_INACTIVE`), `WM_NCACTIVATE` (`wParam` = TRUE) i `WM_SETFOCUS` i każde loguje jako `oskWindowActivated{ msg }` na `warn`. `tools/check-osk-netflix.ps1` (od 8.4, z rozszerzeniami 8.5 i 8.6) wymaga zera takich wpisów po pokazaniu, D-padzie, OK, a od 8.6 po ruchu i klikach. Test odrzuca w plikach okna OSK literały `WebView2`, `HwndHost`, `Popup`, `ToolTip`, `ContextMenu` i `Button`.

Sformułowanie „nowy pomiar tych samych punktów” zastąpić: „odstępstwo powtarza M1–M6 runnerem `tools/osk-overlay-probe/run.mjs` albo, dla okna produktu, kontrolą z licznikami wyżej”.

### M1 (medium). Model panelu i „testy panelu” bez miejsca

**Tekst:**
- AD-9 l. 355: „Fokus klawisza OSK (`focus-pill`) to stan panelu, a nie fokus WPF.”
- Consistency l. 641: „Logikę, którą chcemy testować, wydziela się z typów WPF/WebView2/Win32 do osobnego pliku”.

**Problem:**
- **Zmiana znaczenia.** Wpisy 8.4 („testy panelu pokrywają ruch fokusu”), 8.5 („Testy panelu pokrywają inwentarz, przełączenie „123”, rząd wariantów…”) i 8.6 („testy panelu pokrywają fokus pod kursorem”) powstały, gdy panel mógł być w HTML/TS (Vitest). Po DW-221 można je pisać tylko na modelu bez WPF, bo `MediaStation.Core.Tests` jest `net10.0`.
- **Zły wzór w spike'u.** Referencja trzyma stan fokusu w wyglądzie WPF: `MouseEnter` zmienia `Background` (`OverlayWindow.cs:161-172`).
- **Rozjazd.** Bez miejsca na model 8.4 może zostawić stan w code-behind, a 8.5 i 8.6 nie będą miały czego testować albo każdy wydzieli inny kawałek.

**Fix:** dopisać pod „Panel OSK w WPF”:

> Stan panelu (układ klawiszy, fokus, tryb „123”, rząd wariantów, klawisz pod punktem w DIP) to model w pliku bez WPF i Win32 w `Shell/Osk/`, linkowany do `MediaStation.Core.Tests` (Testy kodu App). Widok WPF tylko go rysuje i podaje mu Actions i punkty myszy. „Testy panelu” to testy xunit tego modelu.

### M2 (medium). Okna pomocnicze WPF i rząd wariantów

**Tekst:** AD-9 l. 353: „W oknie OSK nie ma WebView2 ani `HwndHost`.”

**Problem:**
- **Okna poza zakazem.** `Popup` (także w `ToolTip` i `ContextMenu`) tworzy własne okno najwyższego poziomu. To okno nie ma zmierzonych stylów ani haka `WM_MOUSEACTIVATE`. Podobnie ustawienie `Owner` na okno shella zmienia zachowanie Z-order i minimalizacji, czego nie mierzono.
- **Pokusa w 8.5.** Rząd wariantów ma stać „nad rzędem klawisza źródłowego”, więc `Popup` jest naturalną implementacją. DESIGN.md (`osk-variants-row`) mówi jednak „wewnątrz panelu OSK”.
- **Jeden prostokąt.** Clip (AD-8, `clipHwnd`) i region liczą się z prostokąta jednego okna.
- **Region.** Spine nie mówi, że region trzeba liczyć od nowa, gdy panel urośnie o rząd wariantów. Prototyp robi to w `SizeChanged`.

**Fix:** dopisać do l. 353:

> Okno OSK to jedno okno najwyższego poziomu bez `Owner` i bez okien pomocniczych (`Popup`, `ToolTip`, `ContextMenu`). Panel „123” i rząd wariantów to stan treści tego okna. Rozmiar okna idzie za treścią, z dołem zakotwiczonym. Region i clip liczą się od nowa przy każdej zmianie rozmiaru.

### M3 (medium). Ikony klawiszy specjalnych

**Tekst:** AD-9 l. 357: „Font: Roboto Flex jako statyczne instancje TTF w zasobach App … `web/shell` zostaje przy woff2.”

**Problem:**
- **Ikony.** DESIGN.md `osk-key.specialKeys`: „Usuń (backspace), Spacja (space_bar), 123, Gotowe (check)”. To nazwy Material Symbols Rounded, które `web/shell` ładuje z `@fontsource/material-symbols-rounded` (woff2, `main.tsx:6`). WPF go nie załaduje z tego samego powodu co Roboto Flex.
- **Rozjazd 8.4 i 8.5.** Wpis 8.4 rysuje „Gotowe” z ikoną `check`, a wpis 8.5 „Usuń” i „Spację”. Bez reguły 8.4 wybierze coś po swojemu (Segoe Fluent Icons, `Path` z makiety, sam napis), a 8.5 albo to powtórzy, albo zrobi inaczej.

**Fix:** dopisać do l. 357:

> Ikony klawiszy specjalnych: Material Symbols Rounded jako statyczna instancja TTF (`FILL` 0, `wght` 400, `GRAD` 0, `opsz` 24, jak `@fontsource/material-symbols-rounded/400`), z licencją Apache 2.0 obok. Glify po punkcie kodowym, nie po ligaturze.

Wariant bez drugiego fontu: geometrie `Path` z SVG Material Symbols w słowniku okna OSK. Któryś z nich musi stać w Rule.

### M4 (medium). Słownik tokenów: kolory, jednostki, literały

**Tekst:** AD-9 l. 356: „wartości tokenów z frontmattera `DESIGN.md` (kolory, `rounded`, `spacing`, `typography`, `osk-panel`, `osk-key`, `osk-variants-row`, `focus-pill`) stoją w jednym słowniku zasobów XAML okna OSK, bez literałów poza nim. Test porównuje słownik z frontmatterem…”.

**Problem:**
1. **Kolejność bajtów.** „kolory” to cała paleta, w tym 8-cyfrowe CSS `#RRGGBBAA` (`ground-glow` `#8AB4F812`, `accent-halo` `#8AB4F82E`, `scrim` `#0F1012B8`). XAML czyta `#AARRGGBB`, więc literał przepisany 1:1 przejdzie test porównania napisów i da zły kolor.
2. **Jednostki.** Brak mapowania jednostek. Prototyp używał px z DESIGN.md jako DIP WPF (`Gutter = 112`, `PanelRadius = 22`, `KeyHeight = 56`), a region liczył w pikselach fizycznych przez `GetDpiForWindow` (`ApplyRegion`). Budowa, która przeliczy tokeny na piksele fizyczne w słowniku, rozjedzie się z inną.
3. **Literały.** „bez literałów poza nim” nie ma mechanizmu, a test porównuje tylko słownik.
4. **Miejsce testu.** Nie wiadomo, gdzie test leży: Vitest obok `tokens.test.ts` (jest tam już czytnik frontmattera) czy xunit z drugim czytnikiem.

**Fix:** w l. 356:
- zamiast „kolory” wymienić tokeny, których używa OSK (`surface`, `surface-2`, `text`, `text-3`, `focus`, `focus-ink`, `line`), albo dopisać „8-cyfrowe `#RRGGBBAA` zapisane jako XAML `#AARRGGBB`, test normalizuje”;
- dopisać „1 px tokenu = 1 DIP WPF; piksele fizyczne tylko w regionie i clipie, z `GetDpiForWindow`”;
- dopisać „test w Vitest obok `tokens.test.ts` czyta słownik jako tekst i odrzuca literały `#…` w pozostałych plikach okna OSK”.

### M5 (medium). Font i wygląd przedstawione jak zmierzona konfiguracja

**Tekst:**
- AD-9 l. 352: „Konfiguracja okna jest ta, którą spike 8.1 zmierzył … Odstępstwo od niej wymaga nowego pomiaru tych samych punktów:” (nagłówek nad wszystkimi pięcioma punktami).
- l. 357: „na `opsz` 32 i w wagach, których używa OSK … więc instancje wycina budowa”.

**Problem:**
- **Nie mierzono.** Punkty „Wygląd” i „Font” stoją pod nagłówkiem, który mówi o pomiarze. Spike tego nie mierzył: prototyp miał wartości wpisane w kod i rysował Segoe UI (plan, „Ustalenia”, punkt 2: „w prototypie panel WPF rysował Segoe UI”). Że Roboto Flex nie da się użyć w WPF, wiadomo z sieci (wpis `version` w memlogu), a nie z pomiaru.
- **Cichy fallback.** WPF przy złym URI fontu albo niezgodnej nazwie rodziny po cichu bierze font systemowy. Obecne kontrole tego nie wykryją.
- **Wagi.** „w wagach, których używa OSK” to dziś jedna waga: `osk-key` i `osk-variants-row` biorą `typography.tab`, czyli 30px i 500.
- **„Budowa”.** Nie wiadomo, czy instancje wycina budowa wpisu, raz i z zatwierdzeniem pliku, czy krok MSBuild z Pythonem i fontTools, którego nie ma w Stack.

**Fix:**
- l. 352: zawęzić nagłówek do trzech pierwszych punktów („Okno … zmierzone w 8.1”), a „Wygląd” i „Font” oznaczyć jako decyzję bez pomiaru.
- l. 357 zastąpić: „jedna instancja `wght` 500, `opsz` 32 (`typography.tab`), z polskimi znakami, wycięta raz przez budowę wpisu 8.4 (`fontTools varLib.instancer` z Roboto Flex 3.200, komenda w komentarzu obok pliku), zatwierdzona w repo, bez kroku w MSBuild”.
- Dopisać: „okno OSK loguje przy starcie rozwiązaną rodzinę (`GlyphTypeface.FamilyNames`), a `check-osk-netflix.ps1` wymaga Roboto Flex”.

### M6 (medium). Stary punkt „Pomiar [ticket 8.1]” i DW-221 poprawia tylko memlog

**Tekst:** `.memlog.md`, decyzja AD-9: „ponowna budowa 8.1 zastępuje w nim zdanie, że technika czeka na architekturę, odsyłaczem do tej decyzji”. Consistency l. 648: „decyzja trafia do `description` wpisu, a ponowna budowa poprawia AD według pierwszego punktu”.

**Problem:**
- **Sprzeczny tekst po scaleniu.** Punkt „Pomiar [ticket 8.1]” na gałęzi 8.1 mówi: „**Technika panelu: WPF według reguły planu 8.1, decyzja czeka na architekturę (DW-221).** … więc przed startem wpisu 8.4 Winston wybiera: wyjątek AD-2 dla panelu OSK albo pomiar WebView2 przez `CoreWebView2CompositionController`”. Po scaleniu AD-9 będzie miało obok siebie tę decyzję i jej rozstrzygnięcie.
- **Polecenie tylko w memlogu.** Polecenie poprawki stoi wyłącznie w `.memlog.md`. Wpis 8.1 w `tickets.toml` jest bez zmian (`git status`: zmienione tylko dwa pliki architektury), a reguła A5 każe zapisać decyzję w `description` wpisu.
- **DW-221 na master.** Na master nie ma DW-221 (0 trafień w `deferred-work.md`). Spine odsyła do wpisu, który wejdzie dopiero ze scaleniem 8.1, i to ze `status: open` i opcjami (a)/(b).

**Fix:** decyzję zapisać w `description` wpisu 8.1 (albo jako `Open` w handoffie dla Orchestratora, gdy ta sesja nie pisze ticketów): wariant (a), odsyłacz do AD-2 „Wyjątek” i AD-9 „Panel OSK w WPF”, zdania punktu „Pomiar” do zastąpienia („decyzja czeka na architekturę (DW-221)” i całe zdanie „Panel w WPF przeczy AD-2 … Winston wybiera …”), a w DW-221 `Update` z decyzją i `status: done`.

### L1 (low). Powód szerszy niż pomiar

**Tekst:**
- AD-2 l. 97: „bo panel WebView2 w oknie z `WS_EX_NOACTIVATE` aktywuje okno nakładki przy kliku”.
- AD-9 l. 353: „W oknie OSK nie ma WebView2 ani `HwndHost`. Okno potomne z innego procesu dostaje `WM_MOUSEACTIVATE` zamiast nakładki i klik ją aktywuje.”
- l. 750: „rozstrzygnięta 2026-11-13 spike'iem 8.1 (ran on UM760): nakładka, z panelem w WPF”.

**Problem:**
- Zmierzono tylko `CoreWebView2Controller` (hosting z oknem potomnym). `CoreWebView2CompositionController` odrzucono bez pomiaru (memlog). `HwndHost` też nie był mierzony, bo spike celowo nie użył kontrolki WPF `WebView2` (plan, Plan Change Log, punkt 2).
- Pole mierzono na stronie lokalnej, nie na Netflixie (DW-222).

**Fix:**
- AD-2: „bo WebView2 z oknem potomnym (`CoreWebView2Controller`) aktywuje okno nakładki przy kliku (spike 8.1, ran on UM760); hostingu wizualnego nie mierzono”.
- AD-9 l. 353: usunąć drugie zdanie, bo to uzasadnienie, a styl spine'u to decyzje.
- l. 750: dopisać „(pole na stronie lokalnej w tym samym kiosku, DW-222)”.

### L2 (low). Wiersz Deferred „Toast z QR”

**Tekst:** l. 735 „Technika rysowania to poprawka AD-2, bo jego wyjątek obejmuje tylko panel OSK”. AD-2 l. 97 ustala już: „powstaje w HTML/TS w WebView2, chyba że dostanie własny wyjątek”.

**Fix:** „Rysuje go WebView2 (AD-2); WPF tylko po własnym wyjątku AD-2 [2026-11-13 (auto), DW-221]”.

### L3 (low). Tabela Design Paradigm

**Tekst:** l. 39 „| Shell | `src/MediaStation.App/Shell` + `web/shell` | host WPF + WebView2, UI w React |”. Po zmianie `Shell/` ma UI w WPF.

**Fix:** „host WPF + WebView2, UI w React; panel OSK w WPF (AD-2, AD-9)”.

### L4 (low). Tryb DPI jako część zmierzonej konfiguracji

**Tekst:** l. 352 „Konfiguracja okna jest ta, którą spike 8.1 zmierzył”.

**Problem:** 8.1 mierzył proces bez manifestu DPI (`SYSTEM_AWARE`, `GetDpiForWindow` = 192). Wpis 8.6 (DW-11) może dodać manifest per-monitor, a spine nie mówi, czy to odstępstwo.

**Fix:** dopisać „proces bez manifestu DPI (`SYSTEM_AWARE`)”. Zmiana w 8.6 powtarza M1, M4 i M5 na oknie produktu.

### L5 (low). Structural Seed

**Tekst:** l. 682 „`Shell/` # WPF + WebView2, most postMessage, okno OSK (WPF, AD-9)”.

**Fix:** dopisać podkatalog, np. `Shell/Osk/` (okno, słownik tokenów XAML, model panelu bez WPF, `Fonts/` z TTF, `OFL.txt` i licencją ikon), żeby 8.4 i 8.5 kładły pliki w jedno miejsce.

### L6 (low). Memlog: „WPF M1-M6 tak”

**Problem:** `osk-overlay-results-local.json` ma `selection.verdict.wpf.points.M5 = false`. Rozjazd `pt` hooka przy clipie (DW-220) plan uznaje za ustalenie, a nie za porażkę drogi, ale „tak” jest nieścisłe.

**Fix:** „WPF M1–M4 i M6 tak; M5: `pt` hooka przy clipie spoza prostokąta (DW-220)”.

### L7 (low). Memlog: założenie o wątku

**Tekst:** „Wątek okna nie jest wiązany, bo pomiar 8.1 nie pokazał zależności od niego dla WPF”.

**Problem:** prototyp był osobnym procesem z własnym wątkiem UI, bez shella i WebView2. Pomiar nie mógł więc pokazać zależności od wątku współdzielonego.

**Fix:** „…bo pomiar 8.1 nie obejmował wątku współdzielonego z shellem; wraca, jeśli budowa 8.4 zobaczy…”.

## Sprawdzone bez uwag

- **AD-16:** okno OSK w WPF nie dotyka mostu `postMessage` ani listy typów Shell → Core.
- **Interop Win32:** punkt „Style i hak okna idą przez `Platform/Window`” jest z nią zgodny. Region i `SetWindowPos` też są interopem, więc wynikają z konwencji.
- **AD-2, wątki:** lista wątków się nie zmienia, a okno OSK w wątku UI mieści się w „UI: WebView2 i WPF”.
- **Zakres wyjątku:** wiersz tabeli zakresu (dopisane AD-2) i komentarz seed zgadzają się z wyjątkiem.
- **Netflix:** otwarte pytanie poprawnie przenosi powtórkę na Netflixie do 8.4.
