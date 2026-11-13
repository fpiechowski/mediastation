---
title: 'Review: weryfikacja poprawki AD-2 i AD-9 „Panel OSK w WPF” (DW-221, 2026-11-13)'
target: ../architecture-mediastation.md
decision-log: ../.memlog.md
date: 2026-11-13
lenses: [verification]
scope: niezacommitowany diff spine na HEAD 5dee169 (AD-2 wyjątek dla okna OSK, AD-9 „Panel OSK w WPF”, Structural Seed, tabela wymagań, Deferred „Toast z QR”, Open Questions „Nakładka nad pełnoekranowym Edge”) oraz 4 nowe wpisy `.memlog.md` z 2026-11-13
evidence: gałąź ticket/8.1-nakladka-osk-nad-edge-w-kiosk-i-technika-rysowania (worktree ancient-crater, commit 47ea347), plan spike'u 8.1, tools/osk-overlay-probe/OverlayWindow.cs i Native.cs, probes/osk-overlay-results-local.json, probes/osk-overlay-shots/local-wpf-m1.png
machine: UM760 (COMPUTERNAME MEDIASTATION, płyta F7BSI, model EliteMini Series)
---

# Review: weryfikacja poprawki „Panel OSK w WPF” (DW-221)

**Werdykt:** decyzja stoi na pomiarze i na sprawdzonych faktach. Wszystkie twierdzenia o fontach, które spine wypowiada, potwierdziłem w sieci i na pliku fontu. Chodzi o brak fontów zmiennych w WPF (#7758), brak woff2, to, że Roboto Flex 3.200 wydaje tylko font zmienny, oraz OFL 1.1 bez Reserved Font Name. Reguły okna zgadzają się z dokumentacją Win32 i z prototypem. Do poprawy jest kompletność tych reguł, a nie ich prawdziwość. Najważniejsze luki:

1. Reguła fontu pomija ikony Material Symbols Rounded, których używają klawisze specjalne OSK (DESIGN.md `osk-key.specialKeys`), a w `web/` są one tylko w woff/woff2.
2. Wycięcie statycznej instancji wymaga `--static`, bo bez niego `varLib.instancer` zostawia font zmienny. `--update-name-table` na Roboto Flex 3.200 pada, więc każda waga dostaje nazwę „Roboto Flex Regular”.
3. AD-9 nie przepisuje całej zmierzonej konfiguracji okna: brakuje `ShowInTaskbar=false` (właściciel to ukryte okno WPF), `Topmost=true`, kolejności `Show()` + `SetWindowPos(... SWP_SHOWWINDOW)` i chwili nadania stylu. Własny `SetWindowPos` nie ma też `SWP_NOOWNERZORDER`, co ma znaczenie, gdy produkt da oknu OSK właściciela w postaci okna shella.
4. Pomiar szedł w osobnym procesie prototypu, a w produkcie okno żyje w wątku UI shella z WebView2. Weryfikacja 8.4 nie powtarza liczników aktywacji.
5. Test tokenów „jak `tokens.test.ts`” nie wymusza zakazu literałów, co pokazał już DW-117.

Źródła odczytane 2026-11-13. „Lokalnie” oznacza odczyt plików na UM760 (HEAD 5dee169 i worktree gałęzi 8.1) oraz analizę pobranego pliku fontu w katalogu tymczasowym poza repo. Spine nie był edytowany. Aplikacji, Edge, prototypu ani `tools/check-*` nie uruchamiano.

## Podsumowanie

| # | Status | Punkt | Wniosek |
| --- | --- | --- | --- |
| V1 | confirmed | „WPF nie obsługuje fontów zmiennych (dotnet/wpf #7758)” | Issue otwarte, milestone Future, ostatnia aktywność 2026-08-22; członek zespołu w 2024: „Sorry, no” |
| V2 | confirmed | „…ani woff2” | Źródło WPF (main i release/10.0) zna tylko `.COMPOSITEFONT .OTF .TTC .TTF .TTE`; nie ma WOFF ani WOFF2 |
| V3 | confirmed + caveat (low) | „Roboto Flex 3.200 wydaje tylko font zmienny” | 3.200 (2023-06-30) to nadal najnowsze wydanie, a jego zip ma tylko zmienny TTF z 13 osiami. Zdanie memlogu „Google Fonts ma statyczny tylko 400” nie powtarza się: dziś pobranie z Google Fonts daje tylko font zmienny |
| V4 | confirmed | „OFL 1.1 bez Reserved Font Name” | OFL.txt na tagu 3.200 i na main nie ma RFN; nameID 13/14 fontu = OFL 1.1; `fsType` = 0 |
| V5 | **caveat (medium)** | „instancje wycina budowa”, „nazwa rodziny może zostać” (memlog), `opsz` 32, polskie znaki | Wykonalne (fontTools 4.68.0), ale bez `--static` wynik jest nadal zmienny, a `--update-name-table` pada na STAT 3.200. Polskie znaki są w fontcie i w instancji |
| V6 | **gap (medium)** | Font okna OSK = tylko Roboto Flex | Klawisze specjalne mają ikony Material Symbols Rounded (`backspace`, `space_bar`, `check`); `web/` ma je tylko w woff/woff2, a upstream tylko jako font zmienny |
| V7 | confirmed + caveat (low) | `WS_EX_NOACTIVATE`, `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, `SWP_NOACTIVATE`, `ShowActivated=false`, zakaz `HwndHost` | Wszystko zgodne z Microsoft Learn. Zakaz `HwndHost` to wniosek z dokumentacji, a nie z pomiaru. Styl nadawany jest po utworzeniu okna, bo prototyp robi to w `SourceInitialized` |
| V8 | **gap (medium)** | „Konfiguracja okna jest ta, którą spike 8.1 zmierzył” | Spine pomija część zmierzonej konfiguracji: `ShowInTaskbar=false` z ukrytym właścicielem, `Topmost=true`, `Show()` przed `SetWindowPos` z `SWP_SHOWWINDOW` i chwilę nadania stylu. Bez `SWP_NOOWNERZORDER` właściciel, np. okno shella, może zmienić miejsce w Z-order |
| V9 | confirmed + caveat (low) | „narożniki `rounded.tile` daje region okna”, „nieprzezroczyste” | Prototyp naprawdę nakłada `CreateRoundRectRgn` (średnica 2×22 px × DPI/96), co widać na zrzucie. Krawędź regionu GDI nie jest wygładzana, a region nie jest liczony ponownie przy zmianie DPI |
| V10 | confirmed | `Focusable=false`, bez `Button` | Prototyp: klawisze to `Border` z `Focusable=false` i `MouseLeftButtonDown`, etykieta to `TextBlock` |
| V11 | **gap (medium)** | Przeniesienie pomiaru do produktu | Prototyp był osobnym procesem z jednym oknem nakładki; w produkcie okno dzieli wątek UI z oknem shella i WebView2. `verify` 8.4 nie sprawdza liczników aktywacji okna OSK |
| V12 | **gap (medium)** | „bez literałów poza nim. Test porównuje słownik z frontmatterem, tak jak `tokens.test.ts`” | `tokens.test.ts` porównuje tylko pary wpisane ręcznie, a DW-117 notował ok. 60 literałów, których nic nie łapało. Wzorzec nie wymusza zakazu literałów |
| V13 | caveat (low) | Tabela Stack | Brak wierszy dla nowych zależności: Roboto Flex 3.200 jako źródło, fontTools do wycięcia instancji, źródło ikon. Wiersz Edge mówi „155 w spike'u”, a DW-221 opiera się na Edge 157.0.4341.46 |
| V14 | wrong rationale (low) | Memlog: wariant (b) wymaga „hostingu DirectComposition, którego WPF nie daje” | SDK przypięty w Stack (1.0.4258.31) ma `WebView2CompositionControl`, kontrolkę WPF z visual hosting. Odrzucenie (b) stoi na innych powodach (niezmierzony, przechwytywanie ekranu), ale ten powód jest nieaktualny |
| V15 | info (unverified) | „Style i hak okna idą przez `Platform/Window`” (CsWin32) | `SetWindowLongPtr` przez CsWin32 w projekcie AnyCPU może dać PInvoke005; nie potwierdzone dla tego API, do sprawdzenia w budowie 8.4 |

## Szczegóły

### V1: brak fontów zmiennych w WPF (confirmed)

Źródło: https://github.com/dotnet/wpf/issues/7758 oraz API GitHuba (`/repos/dotnet/wpf/issues/7758`).
- Tytuł „Support for Variable Fonts”, stan `open`, milestone `Future` (od 2023-09-15), etykieta „Enhancement Requested”, `updated_at` 2026-08-22.
- Członek zespołu na pytanie o postęp w czerwcu 2024: „Sorry, no”. Ostatni komentarz (sierpień 2026) mówi, że alternatywne implementacje WPF i przeglądarki to już obsługują.
- Dokumentacja API WPF ma już moniker `windowsdesktop-11.0` (np. strona `Window.ShowActivated`). Wyszukiwanie nie znalazło zapowiedzi fontów zmiennych w WPF .NET 11. To twierdzenie o braku, ale issue w milestone Future je wspiera.

Spine ma tu rację. Memlog dobrze dokłada „milestone Future”.

### V2: brak woff2 w WPF (confirmed)

Źródło: `src/Microsoft.DotNet.Wpf/src/PresentationCore/MS/internal/FontCache/FontCacheUtil.cs` w dotnet/wpf, gałęzie `main` i `release/10.0`:

```csharp
private static readonly string[] SupportedExtensions = new string[]
    { ".COMPOSITEFONT", ".OTF", ".TTC", ".TTF", ".TTE" };
```

Nie ma tam ani WOFF, ani WOFF2. Uwaga: `@fontsource/material-symbols-rounded` ma też pliki `.woff`, których WPF również nie czyta (V6). Strona Microsoft Learn „Packaging Fonts with Applications” (https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/packaging-fonts-with-applications) potwierdza akcję budowy `Resource`, a nie `EmbeddedResource`, oraz odwołanie `./resources/#Family`. Zgadza się to z „w zasobach App”.

### V3: Roboto Flex 3.200 wydaje tylko font zmienny (confirmed + caveat, low)

Źródła: https://github.com/googlefonts/roboto-flex/releases, API `/repos/googlefonts/roboto-flex/releases`, zip https://github.com/googlefonts/roboto-flex/releases/download/3.200/roboto-flex-fonts.zip (pobrany i wylistowany lokalnie), https://fonts.google.com/download/list?family=Roboto%20Flex.
- Wydania: 3.200 (2023-06-30, „Latest”), 3.100 (2022-04-14), 3.002, 3.001 oraz pre-release `v1.0` „RobotoFlex Static Instances v1.0” (2021-09-23, bez assetów; linki do `GRAD0.zip`, `GRAD-50.zip` i `GRAD50.zip` w gałęzi `static-instances` repozytorium TypeNetwork/Roboto-Flex).
- Zip 3.200 zawiera jeden font, `fonts/variable/RobotoFlex[GRAD,XOPQ,XTRA,YOPQ,YTAS,YTDE,YTFI,YTLC,YTUC,opsz,slnt,wdth,wght].ttf`, oraz raporty diffbrowsers. Nie ma w nim `OFL.txt`, więc `OFL.txt` do zasobów App trzeba wziąć z repozytorium na tagu 3.200.
- Pobranie z Google Fonts daje dziś tylko `RobotoFlex-VariableFont_….ttf`, `OFL.txt` i `README.txt`. Zdanie memlogu „Google Fonts ma statyczny tylko 400” nie powtarza się. Spine go nie cytuje, więc wystarczy poprawić memlog albo dopisać, że stan dotyczy innej chwili.
- Wydanie 3.200 ma ponad 3 lata i nadal jest najnowsze. Warto zapisać wersję źródła w Stack (V13).

### V4: OFL 1.1 bez Reserved Font Name (confirmed)

Źródła: https://raw.githubusercontent.com/googlefonts/roboto-flex/3.200/OFL.txt i `.../main/OFL.txt`.
- Pierwsza linia: „Copyright 2011 The Roboto Flex Project Authors (https://github.com/googlefonts/roboto-flex)”. Po niej nie ma „with Reserved Font Name”, więc instancja może zachować nazwę „Roboto Flex” (OFL, definicja „Reserved Font Name”).
- Tabela `name` fontu: ID 0 „Copyright 2017 The Roboto Flex Project Authors (https://github.com/TypeNetwork/Roboto-Flex)”, ID 5 „Version 3.200;gftools[0.9.32]”, ID 13 to OFL 1.1, ID 14 to `https://scripts.sil.org/OFL`. OS/2 `fsType` = 0, czyli osadzanie bez ograniczeń. Microsoft Learn dodaje, że WPF i tak nie sprawdza `fsType`.

### V5: wycięcie instancji (caveat, medium)

Lokalnie, poza repo, uruchomiłem `uvx --from fonttools` (fontTools 4.68.0, najnowsze na PyPI 2026-11-13) na zmiennym TTF z zipu 3.200:
- `fvar`: `opsz` 8–144 (domyślnie 14), `wght` 100–1000 (400) oraz 11 osi parametrycznych. Web ustawia `'opsz' 32` na `body` (`web/shell/src/tokens.css:112`, DESIGN.md „Jedna rodzina … opsz 32”) i domyślne wartości pozostałych osi, więc instancja „opsz 32 + waga, reszta domyślna” odpowiada temu, co rysuje shell. To jest potwierdzone.
- `fonttools varLib.instancer -o out.ttf VF.ttf opsz=32 wght=500` bez `--static` daje „Saving partial variable font”, czyli `fvar` zostaje z 11 osiami (437 KB). WPF dostałby znowu font zmienny. Z `--static` powstaje statyczny TTF bez `fvar` (97 KB, `usWeightClass` 500).
- `--static --update-name-table` pada: `ValueError: Cannot find Axis Values {'YOPQ': 79.0, 'XTRA': 468.0, … 'opsz': 32.0, …}`, bo STAT 3.200 nie ma wartości osi dla tych punktów. Instancja zachowuje więc nazwy z fontu zmiennego: ID 1 „Roboto Flex”, ID 2 „Regular”, ID 4 „Roboto Flex Regular”, ID 6 „RobotoFlex-Regular”, także przy wadze 500. Przy dwóch i więcej wagach w zasobach (DESIGN.md: `tab`/`osk-key` 500, `button` 500, a „123” i warianty mogą wziąć inną wagę) wszystkie twarze mają tę samą nazwę pełną i PostScript i różnią się tylko `usWeightClass`. Jak WPF dobierze wtedy `FontWeight`, nikt nie sprawdził.
- Polskie znaki `ąćęłńóśźżĄĆĘŁŃÓŚŹŻ` są w `cmap` fontu 3.200 i w wyciętej instancji.

Poprawka: w AD-9 albo w `description` wpisu 8.4 dopisać „`--static`, wszystkie osie poza `opsz` i `wght` na wartościach domyślnych; nazwy ID 2/4/6 (albo 16/17) ustawia skrypt budowy dla każdej wagi (wolno, bo nie ma RFN)”. Do tego test w `MediaStation.App.Tests`: dla każdego pliku z zasobów `GlyphTypeface.Weight` równa się zamierzonej wadze, a `FontWeight` 500 rozwiązuje się na plik 500. Zapisać źródło (URL zipu 3.200 i SHA256), narzędzie i wersję (V13). Ustalić, czy „budowa” to jednorazowe wycięcie w sesji ticketu z TTF w repo, czy krok MSBuild. Drugie wariant dokłada Pythona i uv do łańcucha buildu i `release.yml`.

### V6: ikony Material Symbols w oknie WPF (gap, medium)

Źródła lokalne: DESIGN.md `components.osk-key.specialKeys: 'Usuń (backspace), Spacja (space_bar), 123, Gotowe (check)'` oraz „Ikony z jednego zestawu: Material Symbols Rounded” (DESIGN.md:502, `.working/review-resolutions.md:35`). `web/shell/src/main.tsx:6` importuje `@fontsource/material-symbols-rounded/400.css` (5.3.9), a katalog `files/` tego pakietu ma tylko `.woff` i `.woff2`.

Źródła w sieci: API `/repos/google/material-design-icons/contents/variablefont` zwraca tylko `MaterialSymbolsRounded[FILL,GRAD,opsz,wght].ttf`/`.woff2` (font zmienny), a licencja repozytorium to Apache-2.0. https://fonts.google.com/download/list?family=Material%20Symbols%20Rounded ma natomiast statyczne `static/MaterialSymbolsRounded-Regular.ttf`, `…-Medium.ttf` i `…_28pt-*.ttf`.

Reguła „Font” w AD-9 mówi tylko o Roboto Flex, więc panel WPF nie ma ustalonego źródła ikon. To ta sama klasa problemu co Roboto Flex (V1, V2). Poprawka: dopisać do AD-9 źródło ikon. Do wyboru jest statyczny TTF Material Symbols Rounded z Google Fonts w wadze i rozmiarze optycznym zgodnym z webem (dziś 400, domyślne `FILL`/`GRAD`) albo geometrie ścieżek w słowniku zasobów XAML. Do tego wersja, plik licencji (sprawdzić, czy Apache-2.0 z upstreamu, czy OFL, jak podaje pakiet fontsource) i objęcie ikon tym samym testem tokenów (V12).

### V7: reguły Win32 a dokumentacja (confirmed + caveat, low)

Źródła: https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles, https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mouseactivate, https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos, https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.showactivated.
- `WS_EX_NOACTIVATE` (0x08000000): „A top-level window created with this style does not become the foreground window when the user clicks it…”. `WS_EX_TOOLWINDOW` nie pojawia się na pasku zadań ani w Alt+Tab. Zgodne.
- `WM_MOUSEACTIVATE`: „The parent window receives this message only if the child window passes it to the DefWindowProc function”, a `MA_NOACTIVATE` = 3 „Does not activate the window, and does not discard the mouse message”. Prototyp zwraca 3 z `handled = true` (`OverlayWindow.cs:356-359`, `Native.cs:20-21`). Zgodne. To zdanie dokumentacji tłumaczy też wynik WebView2 z 8.1, gdzie nakładka dostała 0 `WM_MOUSEACTIVATE`. Zakaz `HwndHost` jest wnioskiem z tego samego mechanizmu: okno potomne dostaje komunikat pierwsze. Pomiaru dla `HwndHost` nie było, ale reguła działa na korzyść bezpieczeństwa, więc to w porządku.
- `ShowActivated`: „must be set to false before the window is shown … setting … after a window is shown has no effect”. Prototyp ustawia je w konstruktorze. Zgodne.
- Zastrzeżenie 1: dokumentacja mówi o oknie „created with this style”, a prototyp nadaje `WS_EX_NOACTIVATE` po utworzeniu, przez `SetWindowLongPtr` w `SourceInitialized`, przed pierwszym `Show()` (`OverlayWindow.cs:85-92`). Pomiar pokazał, że to działa (`WM_ACTIVATE`/`WM_NCACTIVATE`/`WM_SETFOCUS` = 0). Spine nie mówi jednak, kiedy styl ma być nadany. Patrz V8.
- Zastrzeżenie 2: przy `WS_EX_TOPMOST` dokumentacja mówi: „To add or remove this style, use the SetWindowPos function”. Prototyp ORuje ten bit przez `SetWindowLongPtr`, ale skutecznie topmost robią WPF `Topmost=true` i `SetWindowPos(HWND_TOPMOST)`. W spine bit na liście stylów jest w porządku, jeśli czytać go jako wynik, a nie jako sposób nadania. Warto to zaznaczyć jednym słowem.

### V8: zmierzona konfiguracja okna przepisana niepełnie (gap, medium)

Lokalnie `OverlayWindow.cs:69-92, 251-257` (gałąź 8.1) i źródło WPF `PresentationFramework/System/Windows/Window.cs` (dotnet/wpf `main`, `SetTaskbarStatus`, `ShowHelper`):
- Prototyp ustawia też `WindowStyle=None`, `ResizeMode=NoResize`, `ShowInTaskbar=false` i `Topmost=true`, a style rozszerzone nadaje w `SourceInitialized`.
- WPF przy `ShowInTaskbar=false` robi z ukrytego `HwndWrapper` właściciela okna (komentarz w źródle: „To remove the taskbar button for this window it needs to have a non-null parent (we'll create a hidden window for this purpose)”). Zmierzone okno było więc oknem posiadanym przez niewidoczne okno WPF.
- `Show()` przy `Topmost=true` i `ShowActivated=false` idzie w WPF przez `SetWindowPos(HWND_TOPMOST, … SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW)`. Prototyp woła potem jeszcze raz `SetWindowPos(HWND_TOPMOST, 0,0,0,0, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_SHOWWINDOW)`, tym razem bez `SWP_NOOWNERZORDER`.
- Dokumentacja `SetWindowPos`: „SWP_NOOWNERZORDER: Does not change the owner window's position in the Z order”. W prototypie właściciel był niewidoczny, więc to nic nie zmieniało. Jeśli budowa da oknu OSK właściciela w postaci okna shella (`Owner = MainWindow`, co w produkcie jest naturalne), `SetWindowPos` bez tej flagi może przesunąć shell w Z-order nad kiosk Edge. Tego nikt nie mierzył.

Spine pisze „każde pokazanie idzie przez `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)`”, a zdanie „Odstępstwo od niej wymaga nowego pomiaru” działa tylko wtedy, gdy konfiguracja jest zapisana w całości. Poprawka: dopisać do AD-9 konfigurację zmierzoną w 8.1. Okno bez właściciela innego niż ukryte okno WPF (`ShowInTaskbar=false`, żadnego `Owner`), `WindowStyle=None`, `Topmost=true`. Styl rozszerzony nadany w `SourceInitialized`, przed pierwszym `Show()`. Pokazanie to `Show()`, a potem `SetWindowPos(HWND_TOPMOST, …, SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_SHOWWINDOW)`, z `SWP_NOOWNERZORDER` jako dodatkiem bezpiecznym. Zamiast tego wystarczy odesłanie do `OverlayWindow.cs` z commitu 47ea347 jako wzorca zachowania (konwencja „Interop Win32”). Ten commit nie jest jeszcze na master (`tools/osk-overlay-probe` na master nie istnieje), więc odsyłacz musi nazwać commit.

### V9: region okna i nieprzezroczystość (confirmed + caveat, low)

Lokalnie `OverlayWindow.cs:338-350`: `ApplyRegion()` w `SourceInitialized` i `SizeChanged`, `CreateRoundRectRgn(0, 0, w+1, h+1, d, d)` z `d = round(2·22·dpi/96)` i `SetWindowRgn(…, true)`. Zrzut `probes/osk-overlay-shots/local-wpf-m1.png` (obejrzany) pokazuje zaokrąglone rogi panelu nad kioskiem. „Nieprzezroczyste, bo okna warstwowego nie mierzono” zgadza się z planem 8.1 (WebView2 nie rysuje w oknie z `AllowsTransparency`, a WPF ten sam pomiar).

Zastrzeżenia: region GDI to maska pikselowa bez wygładzania krawędzi. Przy `surface` na tle `ground` jest to mało widoczne, ale zrzuty zmniejszone do 1920×1080 nie pozwalają ocenić krawędzi, więc ocena należy do odbioru na UM760. Region liczy się z `GetDpiForWindow` tylko przy `SourceInitialized` i `SizeChanged`, więc zmiana DPI to DW-11 i wpis 8.6. Bez zmiany w spine, wystarczy nota dla 8.4.

### V10: `Focusable=false` (confirmed)

Lokalnie `OverlayWindow.cs:151-182`: klawisz to `Border` (`Focusable = false`, `MouseLeftButtonDown` z `e.Handled = true`), etykieta to `TextBlock`, bez `Button`. `Border` ma `Focusable` domyślnie `false`, a `Window` (kontrolka) domyślnie `true`, ale bez aktywacji nie dostaje fokusu klawiatury, co pomiar M2/M4 potwierdza. Reguła jest zgodna z pomiarem.

### V11: przeniesienie pomiaru do MediaStation.exe (gap, medium)

Pomiar 8.1 dotyczył osobnego exe prototypu, w którego wątku UI była tylko nakładka i okno zastępcze. W produkcie okno OSK żyje w wątku UI `MediaStation.exe` razem z oknem shella i WebView2 (AD-2, memlog `assumption` z 2026-11-13). Memlog uzasadnia, dlaczego nie wiąże wątku (opóźnienie). Zmiana aktywacji i fokusu przy kliku, gdy w tym samym wątku jest okno shella z kontrolką WebView2, nie jest jednak zmierzona. Dokumentacja `SetWindowPos` dodaje: „To use SetWindowPos to bring a window to the top, the process that owns the window must have SetForegroundWindow permission”. W 8.1 M1 szło krótko po starcie procesu prototypu, a w produkcie OSK pojawia się po długim czasie MediaStation w tle.

Wpis 4 w `tickets.toml` sprawdza „foreground i fokus DOM zostają w polu”, ale nie sprawdza liczników `WM_ACTIVATE`/`WM_NCACTIVATE`/`WM_SETFOCUS` okna OSK, które w 8.1 rozstrzygnęły M2 dla WebView2. Wpis 6 sprawdza kursor, ale nie brak aktywacji po kliku. Poprawka: w AD-9 („Odstępstwo … wymaga nowego pomiaru”) uznać hosta `MediaStation.exe` za takie odstępstwo albo dopisać do `verify` 8.4 i 8.6: „liczniki aktywacji okna OSK = 0 po pokazaniu i po klikach, przy żywym oknie shella w tym samym wątku i po minutach MediaStation w tle”.

### V12: test tokenów nie wymusza zakazu literałów (gap, medium)

Lokalnie `web/shell/src/tokens.test.ts`: pary nazw właściwości i ścieżek frontmattera są wpisane ręcznie (komentarz w liniach 1–3: „The pairs are listed by hand”), a właściwość bez tokenu nie jest sprawdzana. DW-117 („`tokens.css` … ma ok. 60 wartości wpisanych na stałe i nic nie porównuje go z frontmatterem”) pokazuje, że sam test par nie chroni przed literałami.

Spine wiąże dwie rzeczy: „bez literałów poza nim” i „test jak `tokens.test.ts`”. Pierwszej druga nie wymusza. Poprawka: nazwać w AD-9 sposób wymuszenia. Test sprawdza, że każdy klucz słownika XAML ma ścieżkę we frontmatterze (a nie odwrotnie), oraz skanuje XAML i C# okna OSK pod kątem literałów koloru, rozmiaru i promienia poza słownikiem. Dopisać też, gdzie test żyje: `MediaStation.App.Tests` (xunit.v3) czy vitest czytający `.xaml`. Ścieżka `DESIGN.md` jest dla obu dostępna.

### V13: tabela Stack (caveat, low)

Lokalnie `architecture-mediastation.md` (Stack). Zmiana wprowadza zależności, których tabela nie ma: Roboto Flex 3.200 (zip i `OFL.txt` z tagu), fontTools (4.68.0, `varLib.instancer --static`) i źródło ikon (V6). Pakiety web są zgodne z rejestrem: `@fontsource-variable/roboto-flex` 5.3.0 to `latest` na npm (opublikowany 2026-07-19), a `web/package.json` ma 5.3.0. Wiersz „Microsoft Edge … (155 w spike'u)” jest starszy niż pomiar, na którym stoi DW-221 (Edge 157.0.4341.46, plan 8.1). Poprawka: dodać wiersze z wersjami albo jedno zdanie w AD-9 z wersją źródła i narzędzia.

### V14: powód odrzucenia wariantu (b) nieaktualny (wrong rationale, low)

Źródło: https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.wpf.webview2compositioncontrol (moniker `webview2-dotnet-1.0.4258.31` obecny). Klasa ma opis „Visual hosting version of the WebView2 control”, a mysz przekazuje przez `CoreWebView2CompositionController.SendMouseInput`. Uwaga z dokumentacji: „uses a GraphicsCaptureSession to capture the screen content from the underlying browser processes … lower framerates … DRM protected content will fail”. Według notatek wydań SDK kontrolka przeszła z Experimental do Stable w prerelease 1.0.3079 (styczeń 2025).

Memlog mówi, że (b) wymaga „hostingu DirectComposition, którego WPF nie daje”. Przypięty SDK taki hosting daje, tylko przez przechwytywanie ekranu. Decyzja (a) stoi dalej: (b) jest niezmierzony, przechwytywanie ma swój koszt, a kontrolka to WPF `Control`, który może brać fokus. Poprawka: w memlogu zastąpić ten powód zdaniem o `WebView2CompositionControl` (GraphicsCapture, niższy framerate, niezmierzony brak aktywacji). Spine tego powodu nie cytuje.

### V15: CsWin32 a `SetWindowLongPtr` (info, unverified)

Źródło: https://microsoft.github.io/CsWin32/docs/ArchSpecificAPIs.html: w projekcie AnyCPU API zależne od architektury dają PInvoke005 i nie są generowane. Można to obejść przez `CsWin32PlatformTarget`. `MediaStation.App.csproj` nie ma `PlatformTarget`, a `NativeMethods.txt` nie ma jeszcze `SetWindowLongPtr`, `GetWindowLongPtr`, `SetWindowRgn` ani `CreateRoundRectRgn`. Nie potwierdziłem, że metadane oznaczają akurat `SetWindowLongPtr` jako zależne od architektury. To wskazówka dla budowy 8.4, a nie błąd spine. Obejścia to `SetWindowLong` z `GWL_EXSTYLE` (styl ma 32 bity) albo `CsWin32PlatformTarget`.

## Co sprawdziłem i nie znalazłem problemu

- Wyjątek AD-2 obejmuje tylko okno OSK. Wiersz Deferred „Toast z QR” konsekwentnie wymaga osobnej poprawki AD-2.
- Liczby z memlogu (M1–M6, 4 ms, 141 MB, 344 MB, 2,4 s, Edge 157.0.4341.46, 3840×2160 przy 200%) zgadzają się z Implementation Notes planu 8.1 i z polem `selection` w `osk-overlay-results-local.json` (`technique: wpf`, `warmMedianMs` 4.1 i 20.5).
- `src/MediaStation.App/MediaStation.App.csproj`: `net10.0-windows`, `UseWPF`, `Microsoft.Web.WebView2` 1.0.4258.31, zgodnie ze Stack.
- Tokeny wymienione w AD-9 (`osk-panel`, `osk-key`, `osk-variants-row`, `focus-pill`, `rounded.tile` 22px, `typography.tab` 30px/500) istnieją we frontmatterze `DESIGN.md`.

## Źródła

- https://github.com/dotnet/wpf/issues/7758 (oraz API `api.github.com/repos/dotnet/wpf/issues/7758`)
- https://raw.githubusercontent.com/dotnet/wpf/main/src/Microsoft.DotNet.Wpf/src/PresentationCore/MS/internal/FontCache/FontCacheUtil.cs (oraz gałąź `release/10.0`)
- https://raw.githubusercontent.com/dotnet/wpf/main/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Window.cs
- https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/packaging-fonts-with-applications
- https://github.com/googlefonts/roboto-flex/releases, https://github.com/googlefonts/roboto-flex/releases/tag/3.200, https://github.com/googlefonts/roboto-flex/releases/tag/v1.0, API `api.github.com/repos/googlefonts/roboto-flex/releases`
- https://github.com/googlefonts/roboto-flex/releases/download/3.200/roboto-flex-fonts.zip (pobrany do katalogu tymczasowego poza repo i przeanalizowany fontTools 4.68.0)
- https://raw.githubusercontent.com/googlefonts/roboto-flex/3.200/OFL.txt, https://raw.githubusercontent.com/googlefonts/roboto-flex/main/OFL.txt
- https://fonts.google.com/download/list?family=Roboto%20Flex, https://fonts.google.com/download/list?family=Material%20Symbols%20Rounded
- API `api.github.com/repos/google/material-design-icons/contents/variablefont` i `/license`
- https://registry.npmjs.org/@fontsource-variable%2Froboto-flex, https://pypi.org/pypi/fonttools/json
- https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles
- https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mouseactivate
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos
- https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.showactivated
- https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.wpf.webview2compositioncontrol, https://learn.microsoft.com/en-us/microsoft-edge/webview2/release-notes
- https://microsoft.github.io/CsWin32/docs/ArchSpecificAPIs.html
