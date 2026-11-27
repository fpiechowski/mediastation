---
type: epic
title: "Odtwarzacz Netflixa pilotem: pasek kontrolek"
parent: initiative-mediastation-mvp
covers: [CAP-8, CAP-9]
after: []
assignee: ""
refined: true
risk: medium
---

# Odtwarzacz Netflixa pilotem: pasek kontrolek

## Description

CAP-8 na odtwarzaczu: dziś na `watch` ring nie chodzi po kontrolkach odtwarzacza (play, następny odcinek, głośność, przewijanie, odcinki), a ↓ otwiera od razu panel dźwięku i napisów (DW-198). Kierunek docelowy UX jest w EXPERIENCE („Kierunek docelowy: pasek kontrolek odtwarzacza”): ↓ pokazuje pasek kontrolek z ringiem, a OK otwiera panel kontrolki; zostają klawisze oglądania, nakładka, przycisk pominięcia oraz W3, W4, W8 i W9, a zmieniają się W1, część W2, W5, W6 (miejsce paska w łańcuchu), W7, W10 i J5. Ta sama gałąź `watch` drivera daje dziś przyciskowi pominięcia pierwszeństwo przed nakładką przerywającą, wbrew EXPERIENCE W6 (DW-219), więc epika poprawia też tę kolejność. Do budowy obowiązują W1–W10.

## Outcome

Pilotem da się dojść do każdej kontrolki odtwarzacza Netflixa i jej panelu, a nakładka przerywająca ma pierwszeństwo przed przyciskiem pominięcia; sygnałem jest success CAP-8 na `watch`.

## Done when

Prowizoryczny (2026-11-27 (auto), Sofia, inception, ran on UM760): z EXPERIENCE („Kierunek docelowy: pasek kontrolek odtwarzacza”) i CAP-8. Wpis 4 zastępuje go ostatecznym po pomiarze (wpis 1), UX (wpis 2) i architekturze (wpis 3).

1. Na `watch` przy zwykłym oglądaniu ↓ pokazuje pasek kontrolek Netflixa z ringiem na play/pauzie albo na kontrolce użytej ostatnio przy tym tytule. ←/→ przesuwają ring po rzędzie przycisków, ↑/↓ przenoszą go między osią czasu a rzędem, OK działa jak klik. Pełny ekran i zgłoszenie problemu nie mają ringu.
2. Kontrolka z panelem (odcinki, dźwięk i napisy, prędkość, głośność) otwiera na OK swój panel z ringiem w środku. Ruch i wybór jak W3 i W4, ring jak W9. Back z panelu wraca na przycisk paska, Back na pasku chowa pasek, a `history.back` działa tylko przy schowanym pasku. Panel zamknięty przez Netflixa oddaje ring przyciskowi albo ring znika z paskiem (W7).
3. Głośność z paska zmienia tylko głośność odtwarzacza; poza paskiem ↑/↓ jej nie zmieniają (W2). Lista zaufanych klawiszy strony AD-1 (`Space`, `ArrowLeft`, `ArrowRight`) się nie zmienia, chyba że wpis 3 ją poprawi; kontrolka, która przyjmuje tylko klawiaturę, zostaje bez ringu.
4. Pierwszeństwo: nakładka przerywająca > panel > pasek > przycisk pominięcia > oglądanie. Przy nakładce i przycisku pominięcia naraz ring i OK należą do nakładki (W6, DW-219).
5. Pasek z ringiem nie chowa się, dopóki użytkownik naciska klawisze, a po czasie z EXPERIENCE chowa się razem z ringiem. Wyjście z aplikacji przy pasku albo panelu daje powrót na pauzie bez paska, panelu i ringu, a OK wznawia (W8).
6. Weryfikacja zintegrowana na bieżącej maszynie: Vitest na fixture'ach paska i paneli, `--smoke netflix` przechodzi, `tools/check-netflix-dpad.ps1` i `tools/check-netflix-pause.ps1` kończą się kodem 0 albo mają nazwany znany czerwony krok z wpisem DW, J5 przez pasek biegnie w żywej kontroli. Prawdziwy pilot w zbiorczym odbiorze na UM760.
7. Każdy otwarty wpis rejestru z `owner: epic-netflix-player` ma `status: done` albo `Update` z datą, powodem i nowym właścicielem.

## Boundaries

Gałąź `watch` drivera Netflixa (`web/page/drivers/netflix`), pasek kontrolek i panele kontrolek, łańcuch pierwszeństwa nakładki, panelu, paska i przycisku pominięcia. Poza tym kontrole i sondy Netflixa w `tools/` (wpisy 10–12). Nie: klawiatura ekranowa (epic-osk), z wyjątkiem DW-299 i DW-339 (wpisy 13 i 14, Notes 2026-11-27), karty do oceny (epic-do-oceny), hotfix drivera i jego ścieżka (epic-deploy-resilience).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-8
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1, AD-6 („Panel dźwięku i napisów na `watch`”, pierwszeństwo), AD-7, AD-13 („Hotfix drivera”)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → „Odtwarzacz Netflixa (`watch`)”, W1–W10, J5, „Kierunek docelowy: pasek kontrolek odtwarzacza”
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-198, DW-219, DW-134

## Notes

- Decision (2026-11-11 (auto), Sofia, replan epic-osk po epice 12): epika powstaje z DW-198 i DW-219 według rekomendacji UX (`8992f66`): osobna epika odtwarzacza po epikach MVP, które jeszcze czekają, a nie `epic-osk`, bo nie dotyczy klawiatury, a przepisuje gałąź `watch` drivera. Szkielet bez cięcia na wpisy; inception ma pomiar, architekturę i refinement UX.
- Decision (2026-11-11 (auto), Sofia): DW-219 może pójść wcześniej jako hotfix drivera (AD-13, „Hotfix drivera”: bez zmiany kontraktów), jeśli obserwacja DW-134 w odbiorze epic-do-oceny pokaże nakładkę i przycisk pominięcia naraz; wtedy sesja, która prowadzi tablicę, robi z niego wpis w backlogu i wyjmuje go z tej epiki.
- Deferred (2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), zamknięcie epic-osk): przy inception tej epiki (pomiar na żywym odtwarzaczu) wziąć obserwacje przeniesione z epic-osk, bo epika zmienia `web/page` i uruchamia kontrole D-pada i pauzy jako bramki: DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156 (wrócił w E2E 8.21 #3: `watch-keys-paused-left` 10,04 s przy limicie 10 s), DW-165, DW-180, DW-186, DW-211, DW-213, DW-214, DW-229, DW-230, DW-255; żywe pomiary na koncie: DW-86 (prawdziwy `limit`), DW-87 (inny profil, tylko za zgodą użytkownika), DW-88 (profil z PIN-em); DW-299 (klawiatura bez pola na `search`, wpis dopiero po zgodzie użytkownika na przebieg `tools/check-netflix-pause.ps1`). Wpisy zostają `open` jako obserwacje; wpis rejestru dostaje Update przy każdym przebiegu bramki.
- Decision (2026-11-27 (auto), Sofia, inception, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): cięcie na 15 wpisów w `tickets/tickets.toml`, w trzech lane. Lane decyzji: spike 1 (pomiar paska na żywym odtwarzaczu), 2 (Sally: UX paska), 3 (Winston: AD-6, AD-7, AD-1), 4 (Sofia: ostateczny Done when i przegląd wpisów 5–9). Lane gałęzi `watch`: 5–9. Przed nim 11 (kontrola pauzy, bo jej krok 9b to znany czerwony krok bramki każdego wpisu lane) i 14 (OSK, DW-339). Po nim 10 (kontrola D-pada), 13 (PageRuntime poza odtwarzaczem) i 12 (narzędzia Netflixa), na końcu 15 Refactor sweep. Kolejność po przeglądzie zbioru (subagent, sekcje Set i Dependencies): 11 przed 5, 14 przed 13, 13 po 9. Reguła cięcia: wpisy, które zmieniają ten sam kod, stoją w jednym lane po kolei; warunki wstępne z EXPERIENCE („Kierunek docelowy”, punkty 1–3) idą przed kodem, bo tylko żywy odtwarzacz mówi, które kontrolki przyjmują niezaufany klik.
- Decision (2026-11-27 (auto), Sofia): pierwszy wpis to spike 1, bo jest najmniej pewny: od niego zależy, które kontrolki dostaną ring i czy potrzebna jest poprawka AD-1. Tracer bullet kodu to wpis 6 (↓ pokazuje pasek z ringiem, ←/→, OK, Back). Wpis 5 (DW-219) idzie przed tracerem, bo jest mały, a reguła W6 jest już zdecydowana.
- Decision (2026-11-27 (auto), Sofia): UX, architektura i ostateczny Done when to wpisy 2, 3 i 4 tej epiki, a nie osobne sesje Orchestratora. Ticket lead uruchamia w worktree wpisu sesję Sally, Winstona albo Sofii jako etap dev, a zmiana dokumentu idzie do repo przez merge Build leada. Powód: to ostatnia epika inicjatywy, więc żadna inna inception nie czyta w tym czasie architektury ani EXPERIENCE (AGENTS.md, „Sessions”). Etap E2E tych wpisów: nie dotyczy, z powodem w planie.
- Decision (2026-11-27 (auto), Sofia): Done when jest prowizoryczny, z EXPERIENCE („Kierunek docelowy”) i CAP-8, żeby Build lead mógł budować. Wpis 4 zastępuje go ostatecznym i przegląda wpisy 5–9 w miejscu (te same `id`).
- Decision (2026-11-27 (auto), Sofia): żywe przebiegi wszystkich wpisów trzymają się tego, co już robią kontrole `tools/check-*` i sonda 12.9: kopia profilu albo kafelek kontroli na cdpPort 9230, tylko tytuł z `progress-card` z adresu, bez wyboru profilu, pauza i powrót pozycji na końcu. Kontrolki następnego odcinka i pozycji panelu odcinków nie klika żaden żywy przebieg (inny odcinek na koncie); sprawdza je Vitest. Pomiar poza tymi granicami to decyzja użytkownika: wpis kończy się `blocked`.
- Decision (2026-11-27 (auto), Sofia): każdy wpis, który zmienia `web/page`, uruchamia `tools/check-netflix-dpad.ps1` i `tools/check-netflix-pause.ps1` jako bramki regresji (jak w epic-osk, 2026-11-11). To istniejące żywe kontrole, więc DW-299 (wpis 13) nie czeka już na osobną zgodę użytkownika na przebieg kontroli pauzy; użytkownik może to uchylić w zbiorczym odbiorze.
- Decision (2026-11-27 (auto), Sofia): ścieżka hotfixu DW-219 (Notes 2026-11-11) nie obowiązuje: epic-do-oceny wyszła z MVP (2026-11-15), więc obserwacja DW-134 nie przyszła. DW-219 to wpis 5.
- Decision (2026-11-27 (auto), Sofia): wyjątek od Boundaries dla DW-299 (`web/page/runtime`, OSK bez pola na `search`, wpis 13) i DW-339 (`src/MediaStation.App/Shell/OskWindow.xaml.cs`, seria „Usuń”, wpis 14). Epic-osk jest zamknięta, a oba wpisy rejestru mają właściciela w tej epice. DW-339 potwierdza prawdziwy pilot-mysz w zbiorczym odbiorze na UM760.
- Decision (2026-11-27 (auto), Sofia): 15 wpisów to więcej niż typowe 8–12, ale epika zostaje jedna. Wpisy 10–14 to małe wpisy rejestru bez wspólnego wyniku, a osobna epika dla nich po ostatniej epice MVP dałaby drugi szkielet bez korzyści dla zbiorczego odbioru.
- Decision (2026-11-27 (auto), Sofia): sweep jest wpisem 15 i czeka na wszystkie inne. Bez zamykającego zestawu end-to-end: J5 przez pasek ma żywą kontrolę we wpisie 9, a pełny odbiór to zbiorczy odbiór na UM760 (decyzja użytkownika 2026-11-24).
- Decision (2026-11-27 (auto), Sofia): pliki liści tylko dla bugów: bug 14 ma plik z pełnymi kryteriami (`refined: true`), bo bug wymaga ich przed startem; reszta buduje się z `tickets.toml`, jak w epic-deploy-resilience. Wpisy 13 i 14 pokrywają CAP-9 (OSK), więc epika ma `covers: [CAP-8, CAP-9]`; `[[epic]]` w `tickets/tickets.toml` inicjatywy ma dalej tylko CAP-8 (poza zakresem tej sesji).
- Decision (2026-11-27 (auto), Sofia): pokrycie rejestru. Wpisy z biletem: DW-180 (1), DW-219 (5), DW-198 (cała epika, wpisy 1–9), DW-146, DW-147, DW-152, DW-156 (10), DW-165, DW-211, DW-214, DW-230, DW-255 (11), DW-186, DW-213, DW-229 (12), DW-154, DW-299 (13), DW-339 (14). Obserwacje bez biletu, z `Update` w rejestrze przy każdym przebiegu bramki: DW-126 i DW-150 (pojedyncze zabłąkane klawisze, nie odtworzone; kontrola D-pada już je zgłasza), DW-151 (tożsamość wiersza wymaga przerysowania z innymi wierszami nad ringiem, którego nie da się wywołać; fakt z DW-154 pokaże, kiedy recover działa). Żywe pomiary na koncie poza granicami kontroli, w zbiorczym odbiorze na UM760: DW-86 (prawdziwy `limit` wymaga dwóch innych strumieni), DW-87 (inny profil tylko za zgodą użytkownika, bo zmienia ostatnio używany profil konta), DW-88 (profil z PIN-em, gdy konto go ma).
