---
id: 8
type: story
title: "Nowe okno strony WWW otwiera się na pełnym ekranie i zamyka się przez Wstecz"
parent: epic-wlasne-kafelki
covers: [E02-REQ-11]
okrs: [OKR-1]
invariants: [INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - tools/probe-tiles.mjs
  - src/MediaStation.App/Hosts/Browser/BrowserHost.Website.cs
  - src/MediaStation.App/Hosts/Browser/CdpTargets.cs
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
after: [3, '1.3']
refined: true
hitl: false
risk: medium
tracker_id: "MED-202"
remote: "nimbalyst://MED-202"
tracker_status: in-progress
---

# Nowe okno strony WWW otwiera się na pełnym ekranie i zamyka się przez Wstecz

## Description

Okno otwarte przez stronę, na przykład logowanie, należy do tego samego kafelka. Jest na pełnym ekranie, a Wstecz i klawiatura działają na nim. Bilet naprawia też DW-601: adopcja po restarcie może dziś wziąć złe okno. Sonda kafelków na UM760 potwierdziła, że lista celów CDP i `Browser.setWindowBounds` wystarczą przy `--kiosk` (fakty w Notes).

„Nowe okno” to każdy nowy cel `page` w Edge kafelka, poza `devtools://` i `edge://`. Może to być osobne okno albo karta w oknie głównym. „Okno bieżące” to najnowsze otwarte nowe okno, a bez nich okno główne.

## Requirements

- **E02-REQ-11 — Wykrycie:** WHEN strona kafelka `website` otworzy nowe okno, BrowserHost shall przejąć je z listy celów w ciągu 2 s.
- **E02-REQ-11 — Pełny ekran:** BrowserHost shall ustawić nowemu oknu `windowState: fullscreen` z `windowId` z `Browser.getWindowForTarget`, jako liczbą 64-bitową.
- **E02-REQ-11 — Okno główne:** BrowserHost shall nie zmieniać położenia ani stanu okna głównego.
- **E02-REQ-11 — Okno bieżące:** MediaStation shall kierować foreground, Wstecz i klawiaturę ekranową do okna bieżącego.
- **E02-REQ-11 — Wstecz w historii:** WHEN użytkownik naciśnie Wstecz poza pierwszą stroną okna bieżącego, BrowserHost shall cofnąć to okno.
- **E02-REQ-11 — Wstecz zamyka:** WHEN użytkownik naciśnie Wstecz na pierwszej stronie nowego okna, BrowserHost shall zamknąć je przez `Page.close`.
- **E02-REQ-11 — Po zamknięciu:** WHEN nowe okno zniknie, MediaStation shall uznać poprzednie za bieżące bez `CdpLost` i bez wyjścia na ekran główny.
- **E02-REQ-07 — Klawiatura:** WHEN pole tekstowe głównej ramki nowego okna wyśle `textFocus`, MediaStation shall otworzyć klawiaturę dla tego okna.
- **E02-REQ-07 — Zmiana okna:** WHEN okno bieżące się zmieni przy otwartej klawiaturze, MediaStation shall zamknąć klawiaturę.
- **E02-REQ-06 — Drogi:** BrowserHost shall stosować do nowego okna te same reguły wiadomości i metod CDP co do okna głównego.
- **E02-REQ-08 — Tło:** WHILE kafelek jest w tle, MediaStation shall mieć wszystkie jego okna zminimalizowane i wyciszone.
- **E02-REQ-13 — Zamknięcie kafelka:** WHEN MediaStation zamyka kafelek, BrowserHost shall zamknąć wszystkie jego okna i zakończyć proces Edge.
- **E02-REQ-09 — Cel po restarcie (DW-601):** WHEN MediaStation adoptuje kafelek, BrowserHost shall wziąć za główny cel, którego historia zaczyna się od `about:blank`.
- **E02-REQ-09 — Bez znacznika:** IF żaden albo więcej niż jeden cel ma taką historię, THEN BrowserHost shall wziąć ostatni pasujący na liście.
- **E02-REQ-09 — Obce cele:** BrowserHost shall nie brać celu `devtools://` ani `edge://` za okno kafelka `website`.
- **E02-REQ-09 — Okna po restarcie:** WHEN adopcja znajdzie inne cele `page`, BrowserHost shall przyjąć je jako nowe okna.
- **E02-REQ-11 — Błąd:** IF nowe okno nie przyjmie połączenia albo komendy CDP, THEN BrowserHost shall zapisać `warn` i zostawić kafelek działający.
- **E02-REQ-10 — Log:** MediaStation shall nie zapisywać w logu adresu ani tytułu nowego okna.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-8`
- Must not change: typ `web` (wybór celu, lista metod, adopcja); skrypt `website` przyjmuje tylko `hello` i `textFocus`; adopcja nie przeładowuje i nie nawiguje strony.
- Lista metod `website` dostaje tylko `Page.close`, `Browser.getWindowForTarget` i `Browser.setWindowBounds` (AD-31). Test obu list to sprawdza.
- Przy nowym oknie, które wczytało dokument przed rejestracją skryptu, klawiaturę otwiera przycisk Klawiatura, jak przy adopcji.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| Wykrycie i pełny ekran | lista celów: nowe przed starym; karta; `windowId` większy niż 2147483647; cel `edge://` | `setWindowBounds` na nowym oknie z tym `windowId`; `edge://` pominięte | host z fałszywym CDP i listą celów |
| Wstecz | nowe okno: historia 1 wpis, `about:blank`+1, 2 strony | `Page.close`, `Page.close`, krok wstecz | host, Orchestrator |
| Zniknięcie | strona sama zamyka okno logowania; dwa okna, zamknięte starsze | okno bieżące poprawne; brak `CdpLost` | host z fałszywym CDP |
| Okno bieżące | otwarcie i zamknięcie przy otwartej klawiaturze | nowe `AppWindowAttached` z tym samym `rootPid`; klawiatura zamknięta | host, Orchestrator |
| Tło i zamknięcie | Home, ponowne otwarcie, `CloseApp` z dwoma oknami | wszystkie zminimalizowane; wraca bieżące; proces zakończony | Orchestrator, WindowManager, host |
| DW-601 | lista `[okno nowe, edge://, okno główne]`; główne pierwsze na liście; historie bez `about:blank` | cel główny: z `about:blank`, inaczej ostatni; inne przyjęte jako nowe | host z fałszywym CDP |
| Skrypt i log | nowe okno w headless Edge: fokus pola, `trustedKey`, Wstecz | `textFocus` przyjęty, `trustedKey` odrzucony; log bez adresu | L3 fixture, test logu |

Verify: testy .NET z filtrem `Category!=Desktop`, `npm test` i `npm run test:edge` przechodzą. Fałszywy CDP powtarza kształt i kolejność celów oraz historię z raportu sondy (Notes), z danymi wymyślonymi. Test DW-601 ma przed zmianą czerwoną asercję (dzisiejszy `PageWebSocketUrl` bierze pierwszy cel). Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760 i w akceptacji epiki: strona z oknem logowania, Wstecz, Home i powrót.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcja Strona WWW
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Nowe okno strony”, „Metody CDP tylko dla `website`”, „Adopcja `website`”; AD-15 „Zmiana okna”; AD-8; AD-1)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-601

## Notes

- Decision (2026-12-26 (auto), Sofia, ran on ALDER): raport sondy (UM760, 2026-12-26, Edge 159.0.4402.78, wszystkie kroki PASS) potwierdza założenie AD-31:
  - nowe cele `page` stoją na liście `/json/list` przed starymi; lista ma też `background_page` i `service_worker`; zmianę widać po ok. 250–410 ms;
  - `window.open` bez cech daje kartę w oknie kiosku; `popup` daje osobne okno `Chrome_WidgetWin_1` w stanie `normal`, niepełnoekranowe;
  - `Browser.setWindowBounds` z `fullscreen` daje mu cały monitor; po `Page.close` foreground sam wraca do okna głównego;
  - historia nowego okna ma 1 wpis, a okna głównego zaczyna się od `about:blank`;
  - gdy nowe okno jest otwarte, okno główne ma 2159 px wysokości zamiast 2160; po zamknięciu znów 2160. Żadna reguła produktu nie może na tym polegać.
- Decision (2026-12-26 (auto), Sofia): `windowId` w raporcie to `null`, bo sonda zapisuje tylko liczby do 9 cyfr. Komenda `bounds` z tym `windowId` się udała. Stąd wymóg liczby 64-bitowej.
- Decision (2026-12-25 (auto), Epic Lead): ten bilet naprawia też DW-601.
- Decision (2026-12-26 (auto), Sofia): regułę celu głównego po `about:blank` wybrałam z historii w raporcie. Sama kolejność listy nie wystarcza, bo nie mierzyliśmy jej po ponownym użyciu okna głównego. Bilet dopisuje regułę w AD-31 „Adopcja `website`” i oznacza `[zbudowane, ticket 2.8, <data> (auto)]`.
- Decision (2026-12-26 (auto), Sofia): zmiana okna idzie drogą AD-15 „Zmiana okna”. AD nie mówi, jak zminimalizować i zamknąć kilka okien jednego kafelka. Wybiera to plan i dopisuje w AD-31.
