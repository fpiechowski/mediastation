---
title: "Klawisze OSK mają kształt poziomej kapsuły, nie elipsy"
type: 'bugfix'
ticket: 14
created: '2026-11-15'
status: 'built'
baseline_revision: '83a301560713046e0cfdbe15f6d850cddacd2e8b'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Klawisze okna OSK rysują się jako elipsy, a mają być poziomą kapsułą: prostokąt z półokręgami na krótszych bokach (odbiór UM760, DW-269; DESIGN `osk-key` i `focus-pill` z `{rounded.full}`). Słownik tokenów XAML przenosi `9999px` z CSS dosłownie, a WPF przycina zbyt duży promień osobno w każdej osi (połowa szerokości w X, połowa wysokości w Y), więc wychodzi elipsa.

**Approach:** Słownik tokenów (`OskResources.xaml`) trzyma `OskKeyRadius` jako wynik reguły CSS dla `{rounded.full}`: promień przycięty do połowy krótszego boku klawisza, ten sam w obu osiach, czyli `OskKeyHeight / 2` = 28 px sceny. Test słownika sprawdza tę regułę zamiast surowego `9999`, a nowy test na prawdziwym oknie WPF mierzy wyrenderowany kształt klawiszy i pada na dzisiejszej elipsie (test-first).

## Boundaries & Constraints

**Always:**
- Jedno źródło kształtu: `OskKeyRadius` w słowniku, ustawiany tylko w `OskKeyStyle`; `OskKeyFocusedStyle` (`focus-pill`) i `OskKeySourceStyle` dziedziczą go przez `BasedOn`, bez własnego settera `CornerRadius`. Klawisze warstw i rzędu wariantów biorą styl z tego samego `KeyVisual`.
- Pliki okna (`OskWindow.xaml`, `OskWindow.xaml.cs`, `OskWindowChrome.cs`) bez literału promienia; obecne testy literałów dalej przechodzą (`The_window_files_hold_no_size_literal`, licznik `Focusable = false` = 4).
- Nowe komentarze w kodzie po angielsku. Nowe DW biorą kolejny wolny numer z `deferred-work.md` (dziś najwyższy DW-280).

**Never:**
- Zmiany wymiarów klawiszy, układu panelu, kolorów, fontu, `OskPanelRadius` (`{rounded.tile}`) i regionu okna (`RoundCorners`, wpis 18).
- Zmiany `DESIGN.md` (token `{rounded.full}` = `9999px` zostaje), `EXPERIENCE.md`, `web/` (gdyby były potrzebne: `blocked`), skryptów kontroli, operacje zasilania lub ekranu.
- Promień liczony w kodzie okna (konwerter, `ActualHeight`) albo osobny literał w stylu: kształt wynika z jednego klucza słownika.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Litera | `q`, warstwa liter, bez fokusu | 128×56: proste boki górny i dolny na odcinku [28, 100], końce półokręgi r = 28 | brak |
| Szeroki klawisz | „Spacja” 904, „Gotowe” 260, „Usuń” i „123” 200 | proste boki na [28, W − 28], końce r = 28 (nie W/2) | brak |
| Warstwa „123” | klawisz symbolu i „abc” | jak litera i szeroki klawisz | brak |
| Rząd wariantów | long OK na `a`, wariant `ą` | jak litera | brak |
| Fokus (`focus-pill`) | fokus na klawiszu | ten sam kontur co bez fokusu, inne tylko wypełnienie | brak |
| Klawisz źródłowy rzędu | `OskKeySourceStyle` | ten sam kontur | brak |
| Znacznik wariantów | `a c e l n o s z` | kropka dalej w całości wewnątrz kapsuły | brak |
| Trafienie kursorem | środek klawisza, przerwa między `q` i `w`, krawędź okna | bez zmian (`OskWindowHitTestTests`) | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/Shell/OskResources.xaml:34` -- `<CornerRadius x:Key="OskKeyRadius">9999</CornerRadius>`, jedyne użycie w `OskKeyStyle` (linia 91). Komentarz nagłówka (linie 1-9) mówi, że wartości to frontmatter `DESIGN.md`; komentarz linii 32 nazywa tokeny. `OskKeyHeight` = 56 (linia 46, `components.button.height`).
- `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- `KeyVisual` (Border z `Width` z tokenu, wysokość ze stylu), `Present(OskView)` (fokus i źródło przez `Apply`), `CenterOf(OskKey)` i `KeyAt(Point)` (internal dla testów harnessu) to wzór akcesora do dodania. `RoundCorners` używa `OskPanelRadius`; nie ruszać.
- `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs:161` -- dziś przypina `OskKeyRadius` do `Pixels(rounded.full)` (9999). Wzory: `DesignTokens()`, `Dictionary()`, `Number`, `Pixels`, `StyleSetter`.
- `tests/MediaStation.App.Tests/OskWindowHitTestTests.cs` -- wzór testu na prawdziwym oknie: `StaThread.Run`, `new OskWindow(new RecordingLog())`, `CreateHandle()`, `Show()`, `UpdateLayout()`, `[Collection("ForegroundHarness")]`; otwarcie rzędu i warstwy „123” przez `OskPanelModel` (`PointAt`, `Apply(Ok Long)`, `Click(Rows[3][0])`) i `window.Present(model.View)`. XAML okna i słownik są linkowane w `MediaStation.App.Tests.csproj` (font Roboto Flex zastępczy, kształt od niego nie zależy).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:427` -- AD-9 „Wygląd”: tokeny `DESIGN.md` w jednym słowniku, test porównuje każdy klucz z frontmatterem. `.memlog.md` w tym samym folderze.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:2725` -- DW-269 (`status: open`).
- `tools/check-osk-netflix.ps1` -- zrzuty `Save-Evidence` `osk-open` (linia 865, warstwa liter), `osk-symbols` (1155, „123”), `osk-variants` (1180, rząd wariantów); bez zmian, dają zrzuty do E2E.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- internal akcesor wyrysowanego elementu klawisza (jak `CenterOf`: `null`, gdy klawisz nie jest w drzewie wizualnym), komentarz „for the harness tests”; bez zmiany rysowania -- test mierzy element, który okno naprawdę rysuje.
- [x] `tests/MediaStation.App.Tests/OskKeyShapeTests.cs` (nowy) -- przed zmianą słownika test kształtu na prawdziwym oknie: dla `q`, „Usuń”, „123”, „Spacja”, „Gotowe”, klawisza symbolu i „abc”, wariantu `ą` oraz klawisza z fokusem renderuje sam klawisz w jego współrzędnych (np. `DrawingVisual` z `VisualBrush` o `Viewbox` = `(0, 0, ActualWidth, ActualHeight)` w jednostkach absolutnych, `RenderTargetBitmap` w skali 4×), piksel pokryty = alfa ≥ 128; r = `ActualHeight / 2`, W = `ActualWidth`; w każdym rzędzie pikseli lewy brzeg pokrycia leży w odległości r ± 1 px sceny od środka (r, r), a prawy od środka (W − r, r) (miara promieniowa, bo przy stycznej u góry odchyłka w X jest niestabilna), a w pierwszym i ostatnim rzędzie sceny pokryty jest cały odcinek [r + 1, W − r − 1]. Uruchomić na słowniku z `baseline_revision` (dodany tylko akcesor) i zapisać FAIL w Implementation Notes -- wymaganie 4 ticketu.
- [x] `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs` -- w `Radii_spacing_and_key_height_equal_the_design_frontmatter` zastąpić asercję `OskKeyRadius` regułą: wartość jest jedną liczbą (ten sam promień we wszystkich rogach), `Pixels(rounded.full)` ≥ `OskKeyHeight / 2` i `OskKeyRadius` = `Min(Pixels(rounded.full), OskKeyHeight / 2)`; plus: `OskKeyRadius` ustawia tylko `OskKeyStyle`, a style `OskKeyFocusedStyle` i `OskKeySourceStyle` są `BasedOn` niego bez settera `CornerRadius` -- wymaganie 3.
- [x] `src/MediaStation.App/Shell/OskResources.xaml` -- `OskKeyRadius` = 28; komentarz linii 32 i nagłówka: `{rounded.full}` to w CSS promień przycięty do połowy krótszego boku, ten sam w obu osiach, a WPF przycina go osobno w każdej osi (elipsa), więc słownik trzyma wynik reguły CSS dla `OskKeyHeight`, a test pilnuje reguły -- wymagania 1-3.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` -- „Zmiana AD w budowie”: w AD-9 „Wygląd” zdanie ze znacznikiem `[ticket 8.14]` i `(auto)`: `{rounded.full}` przechodzi do XAML jako wynik reguły CSS (połowa krótszego boku, ta sama w obu osiach), a test słownika sprawdza regułę, nie surową wartość; wpis `event` w `.memlog.md` z maszyną.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- przy DW-269 `Update (2026-11-15, ticket 8.14)`: co zbudowano; status zostaje `open` do oceny w odbiorze UM760.

**Acceptance Criteria:**
- Given `dotnet test` na `baseline_revision` i po zmianie, when biegną `OskKeyShapeTests` i `OskWindowSourceTests`, then nowy test kształtu i reguła słownika padają przed zmianą (promień w osi X większy niż połowa wysokości, `OskKeyRadius` 9999) i przechodzą po niej (zapis w Implementation Notes).
- Given otwarta OSK nad `/search?q=` Netflixa na bieżącej maszynie, when kontrola zapisuje zrzuty `osk-open`, `osk-symbols` i `osk-variants`, then na każdym klawiszu (litery, „Usuń”, „123”/„abc”, „Spacja”, „Gotowe”, wariant) i na `focus-pill` widać proste dłuższe boki i półokrągłe końce, bez elipsy i bez odstających rogów ramki fokusu; zrzuty obejrzane i nazwane w planie.
- Given cała zmiana, when biegną kontrole regresji, then `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` kończą się kodem 0 (kroki 1-17), a `git diff <baseline> -- web/` jest pusty.

## Implementation Notes

Build (Dev 8.14, 2026-11-15, UM760: MEDIASTATION / F7BSI / EliteMini Series; komenda z AGENTS.md), test-first.

- Zmienione pliki: `src/MediaStation.App/Shell/OskWindow.xaml.cs` (internal `DrawnKey(OskKey)`: wyrysowany element klawisza albo `null`, jak `CenterOf`, bez zmiany rysowania); `tests/MediaStation.App.Tests/OskKeyShapeTests.cs` (nowy); `src/MediaStation.App/Shell/OskResources.xaml` (`OskKeyRadius` 9999 -> 28, komentarze); `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs`; `architecture-mediastation.md` i `.memlog.md` (AD-9 „Wygląd”, `[ticket 8.14]`, `(auto)`); `deferred-work.md` (Update przy DW-269, status `open`).
- Test kształtu (`OskKeyShapeTests`, 5 testów na prawdziwym oknie): renderuje element klawisza przez `VisualBrush` z `Viewbox` równym jego pudłu (z offsetem, który dał układ, czyli z marginesem 6 px; bez niego pomiar był przesunięty o margines i dawał fałszywe wyniki) w skali 4x; piksel pokryty = alfa >= 128; w każdym rzędzie lewy i prawy brzeg leżą w odległości r ± 1 px sceny od środków (r, r) i (W - r, r), a w pierwszym i ostatnim rzędzie pokryty jest cały odcinek [r + 1, W - r - 1]. Pokrycie: wszystkie klawisze warstwy liter (w tym „Usuń”, „123”, „Spacja”, „Gotowe”), wszystkie warstwy symboli (w tym „abc”), rząd wariantów (w tym `ą`) i klawisz źródłowy rzędu, klawisz z fokusem (`focus-pill`, sprawdzone też wypełnienie `OskFocus`) dla `q`, `m`, „Usuń”, „Spacja”, „Gotowe”.
- FAIL na `baseline_revision` (słownik 9999, dodany tylko akcesor): wszystkie 5 testów `OskKeyShapeTests` padają, np. `q (letters layer, 128x56): left edge in row 0 is 41,1 from the center of the end, expected 28` (elipsa o rx = 64, ry = 28); `OskWindowSourceTests.The_key_radius_is_the_css_clamp_of_rounded_full_to_half_the_key_height`: `Expected: 28, Actual: 9999`. Po zmianie słownika (28): 5/5 i 37/37 przechodzą.
- Test słownika: stara asercja `OskKeyRadius` = `Pixels(rounded.full)` usunięta; nowe testy: `The_key_radius_is_the_css_clamp_of_rounded_full_to_half_the_key_height` (jedna liczba, `rounded.full` >= `OskKeyHeight / 2`, `OskKeyRadius` = `Min(rounded.full, OskKeyHeight / 2)`), `Only_the_key_style_sets_the_key_radius_and_the_focus_and_source_styles_inherit_it` (setter tylko w `OskKeyStyle`, `OskKeyFocusedStyle` i `OskKeySourceStyle` są `BasedOn` bez własnego `CornerRadius`, pliki okna bez `OskKeyRadius` i bez literału promienia) i `The_variants_mark_stays_inside_the_capsule_of_the_key` (wiersz „Znacznik wariantów” z macierzy: róg pudła kropki leży w półokręgu prawego końca).
- Weryfikacja na UM760: `dotnet build MediaStation.slnx -c Release` kod 0, 0 ostrzeżeń, 0 błędów; `dotnet test MediaStation.slnx -c Release` kod 0, 3800 z 3800, a po poprawkach przeglądu (test znacznika wariantów) powtórzone: build 0 ostrzeżeń i 0 błędów, 3801 z 3801; `git diff --stat 83a301560713046e0cfdbe15f6d850cddacd2e8b -- web/` puste. Kontrole na żywo (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, zrzuty `osk-open`, `osk-symbols`, `osk-variants`) należą do etapu E2E: nie biegły.
- Audyt macierzy: litera, szeroki klawisz, warstwa „123”, rząd wariantów, fokus, klawisz źródłowy: `OskKeyShapeTests` (biegną i przechodzą); znacznik wariantów: `The_variants_mark_stays_inside_the_capsule_of_the_key`; trafienie kursorem: bez zmian, `OskWindowHitTestTests` przechodzą.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 19, false 5, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind 1: test znacznika wariantów liczy promień z `OskKeyHeight / 2`, nie czyta `OskKeyRadius`, zakłada 4-częsty margines — poprawione: promień ze słownika, asercje wyrównania Right/Top i długości marginesu (patch)
  - `[false]` `[reject]` Blind 2: `DrawnKey` może zwrócić ukryty klawisz o zerowym rozmiarze — `ShowLayer` zdejmuje wiersze ukrytej warstwy z drzewa, `VariantsCanvas.Children.Clear()` zamyka rząd, więc `IsDescendantOf` jest prawdziwe tylko dla narysowanych klawiszy (istniejący test `A_key_of_the_hidden_layer_is_not_drawn...` to pilnuje przez `CenterOf`)
  - `[low]` `[reject]` Blind 3: tolerancja 1 px nie widzi promienia 26 — promień jest przypięty dokładnie do 28 testem słownika, a test renderowany łapie elipsę o 13 px; zacieśnianie to dodatkowa złożoność bez realnego ryzyka
  - `[false]` `[reject]` Blind 4: nic nie przypina `Height` stylu do `OskKeyHeight` — test renderowany mierzy `ActualHeight` i wymaga r = `ActualHeight / 2`, więc wysokość inna niż 56 przy promieniu 28 wywraca test kształtu
  - `[false]` `[reject]` Blind 5: brak literału promienia w `OskWindowChrome.cs` i kodzie — istniejący `The_window_files_hold_no_size_literal` (3 pliki okna) odrzuca `CornerRadius=<liczba>` i `new CornerRadius(<liczba>)`
  - `[low]` `[reject]` Blind 6: indeksy `Rows[3][0]` i pokrycie fokusu tylko na warstwie liter — wzór z `OskWindowHitTestTests`; fokus używa tego samego stylu `OskKeyFocusedStyle` na każdym klawiszu, a symbole i wariant mają własny test kształtu
  - `[low]` `[reject]` Blind 7: stan planu niespójny (zadania, Auto Run Result, `lenses_ran`) — naprawa to edycja planu, a Finalize zapisuje te pola; zrobione w tym przejściu
  - `[low]` `[reject]` Blind 8: nazwa pliku ticketu `kapsuy` (bez `ł`→`l`) — nazwę nadało narzędzie biletów przy tworzeniu wpisu, wcześniej niż ta zmiana; zmiana nazwy ruszałaby drzewo ticketów, nie warta tego
  - `[low]` `[patch]` Blind 9: nieaktualny zapis weryfikacji i komentarz XAML „see "rounded" below” — pełny build i `dotnet test` powtórzone po poprawkach (3801 z 3801), komentarz zmieniony na „see the comment on the rounded tokens below” (patch)
  - `[false]` `[reject]` Edge 1: `DrawnKey` z `ActualWidth` 0 daje `ArgumentException` — po `UpdateLayout` narysowany klawisz ma rozmiar (Width ze stylu/tokenu, Height 56); ten stan nie występuje w żadnym teście
  - `[low]` `[patch]` Edge 2: test znacznika tylko liczy na wartościach słownika bez wyrównania — jak Blind 1 (patch)
  - `[low]` `[patch]` Edge 3: sprawdzony tylko jeden róg pudła znacznika — test sprawdza teraz wszystkie cztery rogi (patch)
  - `[false]` `[reject]` Edge 4: warunek braku literału obejmuje tylko `OskWindow.xaml` — jak Blind 5, istniejący test obejmuje wszystkie trzy pliki
  - `[low]` `[reject]` Edge 5: `rounded.full` poniżej połowy wysokości daje niejasny komunikat — token `9999px` jest zamierzony; zmiana DESIGN ma wywrócić test, komunikat wystarcza
  - `[low]` `[reject]` Edge 6: twierdzenie „trafienie kursorem bez zmian” — trafiają inne narożniki wewnątrz klawisza (kapsuła zajmuje więcej pudła niż elipsa), ale odstępy między klawiszami to marginesy, a `OskWindowHitTestTests` przechodzą; poprawka to edycja planu
  - `[low]` `[reject]` Verification gap, inne: nazwa testu `Radii_spacing_and_key_height_equal_the_design_frontmatter` mówi o promieniach — kosmetyka, promień klawisza ma osobny test
  - `[low]` `[reject]` Intent 1: wartość `28` w słowniku nie jest wyprowadzona w XAML z `OskKeyHeight` — decyzja planu (Design Notes, 2026-11-15 (auto)): XAML nie liczy, regułę pilnuje test; wymóg „w jednym miejscu” zachowany
  - `[low]` `[reject]` Intent 2: test mierzy klawisz osobno, bez skali `Viewbox` okna i DPI — Design Notes: skala jednolita zachowuje kapsułę; zrzuty w E2E pokażą skalę bieżącej maszyny
  - `[low]` `[reject]` Intent 3: zrzuty `osk-open`, `osk-symbols`, `osk-variants` nie biegły — należą do etapu E2E (brief, plan), nie do tego przejścia
  - `[low]` `[reject]` Intent 4: `focus-pill` to styl tego samego `Border`, nie osobna ramka — kod nie ma osobnego elementu ramki; test mierzy kontur klawisza z fokusem i jego wypełnienie
  - `[low]` `[reject]` Intent 5: kontrola literału obejmuje 2 pliki — zob. Blind 5, istniejący test obejmuje 3
  - `[low]` `[reject]` Intent 6: test mierzy renderowane piksele, nie zadeklarowany promień — to zamierzone (wymaganie 4) i silniejsze, FAIL zapisany w Implementation Notes
  - `[low]` `[reject]` Intent 7: wyjątek w AD-9 „Wygląd” poza intencją — to zapis „Zmiany AD w budowie” z planu (zadanie 4), `DESIGN.md` bez zmian

## Design Notes

- Dlaczego stała 28, a nie wiązanie z wysokością: wysokość klawisza jest tokenem (`OskKeyHeight`), więc promień też może nim być; XAML nie liczy, a konwerter w oknie przeniósłby regułę poza słownik. Test słownika wiąże obie wartości z `{rounded.full}`, więc zmiana wysokości bez promienia wywraca test. (2026-11-15 (auto), plan 8.14)
- Test mierzy kształt w skali sceny klawisza, nie w skali ekranu: `Viewbox` okna skaluje panel jednolicie, a kapsuła w jednolitej skali zostaje kapsułą. Zrzut nad Netflixem w E2E pokazuje skalę bieżącej maszyny. (2026-11-15 (auto), plan 8.14)
- Rząd wariantów i warstwa „123” używają tych samych `KeyVisual` i stylu, więc jedna poprawka słownika pokrywa wszystkie klawisze; test przechodzi po każdej z trzech dróg, żeby to utrwalić.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx -c Release` -- expected: kod 0; FAIL nowych przypadków na `baseline_revision` zapisany w Implementation Notes
- `git diff --stat 83a301560713046e0cfdbe15f6d850cddacd2e8b -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0; zrzuty `osk-open`, `osk-symbols`, `osk-variants` obejrzane według AC 2 i nazwane w planie
  - raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (kroki 1-17); „nie dotyczy” tylko z przyczyn spoza kodu (bramka profilu, `limit`, blokada foreground, brak sesji Netflixa)
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/`)
  - ocena wyglądu przez użytkownika: odbiór epiki na UM760

## Auto Run Result

Etap planu (2026-11-15), `bmad-build-auto` z trasą `full` i zatrzymaniem po planie. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; komenda z AGENTS.md). Gałąź `ticket/8.14-klawisze-osk-maja-ksztat-poziomej-kapsuly-nie-elipsy`, HEAD `83a301560713046e0cfdbe15f6d850cddacd2e8b`, drzewo czyste. Status: `ready-for-dev` (bramka gotowości przeszła po jednej poprawce kolejności zadań). Ryzyko `low` jak w tickecie: badanie kodu nie pokazało więcej (jeden klucz słownika, jeden styl, `web/` nietknięte). Kod nie był zmieniany, nic nie biegło na żywo.

### Przebieg dev (2026-11-15, Dev 8.14, UM760: MEDIASTATION / F7BSI / EliteMini Series)

Status: `built`. `followup_review_recommended: false` (przegląd: 0 uwag `high`, 0 `medium`; poprawki `low`: test znacznika wariantów, komentarz XAML, powtórzona weryfikacja).

- Zmiana: `OskKeyRadius` 9999 -> 28 (`OskKeyHeight / 2`, wynik reguły CSS dla `{rounded.full}`); `DrawnKey` w `OskWindow` (test); `OskKeyShapeTests` (nowy, 5 testów na prawdziwym oknie); test słownika sprawdza regułę i dziedziczenie stylów oraz znacznik wariantów; AD-9 „Wygląd” + `.memlog.md`; Update przy DW-269 (status `open`).
- Test-first: FAIL na `baseline_revision` zapisany w Implementation Notes (5 z 5 `OskKeyShapeTests`, reguła słownika `Expected: 28, Actual: 9999`).
- Przegląd (4 soczewki): 24 uwagi, 5 `false`, 19 `low`; poprawione 4 (wszystkie `low`), odrzucone 20 z zapisanym powodem w Review Triage Log; brak `defer`.
- Weryfikacja na UM760: `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń, 0 błędów; `dotnet test MediaStation.slnx -c Release` 3801 z 3801; `git diff --stat 83a301560713046e0cfdbe15f6d850cddacd2e8b -- web/` puste. Kontrole na żywo i zrzuty (AC 2 i 3, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`) czekają na etap E2E: nie biegły.
- Ryzyka: wygląd w skali ekranu UM760 oceni użytkownik w odbiorze epiki; `Viewbox` okna skaluje panel jednolicie, więc kapsuła ma zostać kapsułą, co pokażą zrzuty E2E.

## E2E checks

Maszyna: UM760 (host MEDIASTATION / płyta F7BSI / EliteMini Series). HEAD: `4bd3a72051a23f48663fa71f0f8cd6f9e0ae9b8b`. Czas: 2026-11-15, ok. 05:19-05:30 (czas lokalny). Aplikacja zbudowana z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0.

| Scenariusz | Komenda / działanie | Wynik | Dowód |
|---|---|---|---|
| AC 3: `check-osk-netflix.ps1` (kroki 1-17) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass, kod 0 | `VERDICT PASS`; krok 8: 11 pokazów, 0 wpisów panelu z `action`, 0 `oskActionApplied` z `kind`/`phase`; warn/error przebiegu: tylko `appIconMissing` x1 (dozwolone); `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\osk-netflix-evidence-20261115-052030` |
| AC 3: `check-netflix-dpad.ps1` (kroki 1-17) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass, kod 0 | `VERDICT PASS`; `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261115-052355` |
| AC 2: `osk-open` (warstwa liter, fokus na `q`) | obejrzany zrzut `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\osk-netflix-evidence-20261115-052030\osk-open.png` | pass | Wszystkie klawisze (litery, „Usuń”, „123”, „Spacja”, „Gotowe”) to pozioma kapsuła: proste boki górny i dolny, półokrągłe końce, bez elipsy. `focus-pill` na `q` (białe wypełnienie) ma ten sam kontur kapsuły; kropki znacznika wariantów (e, o, a, s, l, z, c, n) leżą wewnątrz kapsuły. |
| AC 2: `osk-symbols` (warstwa „123”) | zrzut `osk-symbols.png` | pass | Cyfry, `@ . _ -`, „Usuń”, „Spacja”, „Gotowe” to kapsuły; `abc` z fokusem (`focus-pill`) to szeroka kapsuła z półokrągłymi końcami, bez odstających rogów. |
| AC 2: `osk-variants` (rząd wariantów) | zrzut `osk-variants.png` | pass | Wariant `ą` z fokusem to kapsuła; klawisz źródłowy `a` (jaśniejsze wypełnienie) i reszta klawiatury też kapsuły. |
| AC 3: `git diff --stat 83a3015 -- web/` | wykonane przez build (Implementation Notes) | pass | puste |
| Kontrola pauzy | `check-netflix-pause.ps1` nie biegła | not-applicable | decyzja briefu i planu (DW-166, DW-230; diff nie dotyka `web/`) |

Zrzuty oceniono wzrokiem; ocena wyglądu w skali ekranu UM760 należy do użytkownika w odbiorze epiki. Żadnych operacji zasilania/ekranu, nic nie wpisano w okna użytkownika, kodu produktu nie zmieniono.

E2E verdict: pass
