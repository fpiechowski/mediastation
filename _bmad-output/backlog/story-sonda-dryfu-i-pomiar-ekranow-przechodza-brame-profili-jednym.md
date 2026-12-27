---
id: 65
type: story
title: "Sonda dryfu i pomiar ekranów przechodzą bramę profili jednym kliknięciem"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-238"
remote: "nimbalyst://MED-238"
tracker_status: in-progress
---

# Sonda dryfu i pomiar ekranów przechodzą bramę profili jednym kliknięciem

## Description

Priorytet średni (P2), 2026-12-27 (auto). Zlecił Program Lead.

Nocna sonda dryfu i pomiar ekranów (`tools/drift-probe-capture.mjs`, z `--measure` i bez) mają przejść bramę profili Netflix. Dziś bieg staje na bramie: `capture unexpected-screen: screen browse: the page is the profile gate` (runId `20261227T200329Z-2afc52`, sha `9fd00e13`, ran on ALDER). Edge startuje na nowej kopii profilu, więc brama może stanąć na pierwszym kroku każdego biegu.

Co się zmienia:

- **Kliknięcie.** Gdy strona kroku `browse` jest bramą, narzędzie robi jedno kliknięcie w pierwszy kafelek profilu i idzie dalej. Najwyżej jedno kliknięcie na cały bieg.
- **Krok `profiles`.** HTML bramy z kroku `browse` to zrzut `profiles.html`. Bieg z bramą nie otwiera potem `/ProfilesGate`.
- **Pomiar.** Znacznik bieżącego urządzenia pasuje do prawdziwej postaci. Brak dowodu aktywności daje `unknown`.

Mechanizm kliknięcia i dozwolone polecenia CDP i adresy: **według AD-19 i AD-23 po zmianie z 2026-12-27**.

## Requirements

- **REQ-01 — Jedno kliknięcie:** WHEN ustalona strona kroku `browse` jest bramą profili, narzędzie shall zapisać jej HTML jako `profiles.html`, poczekać, aż minie 8 s od `Page.loadEventFired`, i wywołać raz metodę kliknięcia klienta (AD-19).
- **REQ-02 — Ciąg dalszy:** WHEN brama zniknie po kliknięciu, narzędzie shall dokończyć ten krok i następne kroki, a zrzut kroku shall być ekranem, którego krok oczekuje.
- **REQ-03 — Bez bramy w `browse`:** WHILE krok `browse` nie dostał bramy, narzędzie shall nie wysłać żadnego polecenia `Input.*`, także gdy brama stoi w kroku `profiles`.
- **REQ-04 — Tylko kafelek:** Narzędzie shall nie klikać `profile-selector+add`, `profile-gate-screen+manage` ani żadnego innego elementu poza kafelkiem profilu.
- **REQ-05 — Brak celu:** IF którykolwiek z punktów 1–5 warunku z AD-19 nie jest spełniony, THEN metoda shall odmówić bez żadnej ramki `Input.*`, a bieg shall dać `error profile-gate` ze słowem `no-target` albo `moved`.
- **REQ-06 — Brama zostaje:** IF po kliknięciu i terminie 30 s dalej jest brama, THEN bieg shall dać `error profile-gate` ze słowem `still-gate`, bez drugiego kliknięcia. Błąd albo brak odpowiedzi polecenia myszy shall dać słowo `click-failed`.
- **REQ-07 — Brama wraca:** IF brama staje na dalszym kroku innym niż `profiles`, THEN bieg shall dać `error profile-gate` ze słowem `gate-again`, bez kliknięcia.
- **REQ-08 — PIN i inny ekran:** IF po kliknięciu i terminie 30 s strona pyta o PIN albo nie jest ekranem kroku, THEN bieg shall dać `error profile-gate` ze słowem `other-page`, bez wpisywania tekstu i bez następnego kliknięcia. `limit`, konto w użyciu i brak sesji zachowują dzisiejszy wynik.
- **REQ-09 — Krok `profiles`:** WHEN krok `browse` dostał bramę, bieg shall nie otwierać `/ProfilesGate`. Bieg bez bramy shall otworzyć ten adres jako ostatni krok, bez kliknięcia i z dzisiejszym wynikiem.
- **REQ-10 — Nigdy brama w cudzym pliku:** Narzędzie shall nie zapisać HTML bramy pod nazwą ekranu innego niż `profiles`.
- **REQ-11 — Bieżące urządzenie:** WHEN wiersz urządzenia ma `data-uia` w postaci `device-list+<model>+current-device-badge+ANNOUNCE`, pomiar shall uznać ten wiersz za bieżące urządzenie dla każdego `<model>`, także ze spacją.
- **REQ-12 — Aktywność bez dowodu:** IF żaden wiersz strony urządzeń nie ma znacznika aktywności, THEN pomiar shall dać `occupiesScreen: unknown`, nigdy `no`.
- **REQ-13 — Prywatność:** JSON, `detail`, `evidence`, stderr i teksty wyjątków shall nie zawierać nazwy profilu, identyfikatora profilu, `data-uia` kafelka ani tekstu strony. JSON shall mieć pole `gate { seen, clicks, word }`. Ścieżka w `detail` shall pokazać część z cyfrą albo dłuższą niż 24 znaki jako `<id>` (przedrostek języka zostaje).
- **REQ-14 — Tylko dozwolone wejście:** `send` shall odrzucić przed wysłaniem każde `Input.*` w `account-read` i mysz w `fixture`, przed metodą i po niej. `ACCOUNT_READ_COMMANDS` shall zostać przy 8 poleceniach. Metoda shall wysłać tylko polecenia, parametry i liczbę ramek z tabeli w AD-19. `account-manual` shall odmówić metody.
- **REQ-15 — Wpisy DW:** WHEN ticket się kończy, build shall dopisać do DW-567 i DW-544 linię `Update` z datą, dowodem i odnośnikiem do backlog-65; oba wpisy shall zostać `open` (podział w Notes).
- **REQ-16 — Raz na proces:** Metoda shall działać najwyżej raz na proces: drugie wywołanie shall odmówić bez żadnej ramki, także po odmowie, po błędzie, w nowym kliencie i po nowym `openServiceProfile`. Żadna funkcja ani opcja nie zeruje licznika.
- **REQ-17 — Adres pośredni:** IF po kliknięciu główna ramka wejdzie na adres spoza `allowedPaths`, inny niż logowanie, THEN bieg shall dać `error profile-gate` ze słowem `left-paths` i ze ścieżką. `allowedPaths` shall się nie zmienić.

## Invariants & Boundaries

- Must not change: bieg bez otwarcia `/watch`, bez odtwarzania, bez wpisywania tekstu, bez logowania i wylogowania, bez zmian na koncie; reguła trybu `account-manual`; reguły trybu `fixture`, poza metodą kliknięcia dla testu L3 (AD-19); kody wyjścia i słowa `result` przechwytywania; plan sondy bez ścieżki urządzeń; usuwanie kopii profilu po biegu.
- Poza ticketem: części DW-544 o `settled` i o przedrostkach języka (kliknięcie ich nie wymaga), DW-549, zmiana tekstu AD (Winston), rejestracja zadania nocnego, `src/`, `web/` poza fixture bramy i jednym przypadkiem L3 w `web/page/edge/`.
- Bez zmian `tools/live-run/probe.ps1`, `measure.ps1` i listy powodów AD-22. `tools/cdp.d.mts` zmienia się w tym samym commicie co `tools/cdp.mjs`.
- Zakaz: nie otwieraj i nie kopiuj zrzutów z `%LOCALAPPDATA%\MediaStation\drift-probe\` do repo, do planu ani do handoffu. Mają nazwy profili (`unexpected-browse.html`). Fixture i testy nie mają danych konta.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| REQ-01, REQ-02 | brama w kroku `browse`, potem ekrany | jedno kliknięcie w pierwszy kafelek, najwcześniej 8 s po zdarzeniu load, `captured` | test Node z fixture bramy i fałszywym serwerem CDP |
| REQ-01, REQ-04 | `profiles.html` w Edge headless, tryb `fixture`, skala 1 i 1,5 | jedno zdarzenie `click`, na pierwszym kafelku | L3, `npm run test:edge` |
| REQ-03 | bieg bez bramy w `browse`; brama na `/ProfilesGate` | zero `Input.*` | test Node z fałszywym serwerem CDP |
| REQ-04, REQ-05 | osobny przypadek na każdy złamany punkt 1–5; `+add` i `+manage` w punkcie kliknięcia | `no-target` albo `moved`, zero `Input.*` | `tools/cdp.test.mjs` |
| REQ-06, REQ-07 | brama zostaje; polecenie myszy pada; brama wraca | `error profile-gate` ze słowem `still-gate`, `click-failed`, `gate-again`; razem jedno kliknięcie | test Node z fałszywym serwerem CDP |
| REQ-08 | po kliknięciu ekran PIN (syntetyczny); inna strona | `error profile-gate`, `other-page`, jedno kliknięcie, zero tekstu | test Node z fałszywym serwerem CDP |
| REQ-09 | brama w `browse` | `profiles.html` to brama, brak nawigacji na `/ProfilesGate`, `captured` | test Node z fałszywym serwerem CDP |
| REQ-10 | przypadki `error` wyżej | żaden plik `browse.html` ani inny ekran nie ma bramy | test Node z fałszywym serwerem CDP |
| REQ-11, REQ-12 | syntetyczna strona urządzeń; model ze spacją; brak znacznika aktywności | `currentRows: 1`; `unknown` | test Node `devicesFacts` i `occupiesScreen` |
| REQ-13 | przypadki wyżej z nazwami i id w fixture testu | brak nazw, id, `data-uia` kafelka i tekstu strony w JSON, `detail`, `evidence`, stderr i wyjątkach; pole `gate` jak w AD-23 | asercja na całym wyjściu |
| REQ-14 | `Input.*` przez `send` przed metodą i po niej, w `account-read` i `fixture`; metoda w `account-manual` | odmowa przed wysłaniem | `tools/cdp.test.mjs` |
| REQ-14 | jedno kliknięcie | całe ramki równe tabeli z AD-19 | `tools/cdp.test.mjs` |
| REQ-16 | drugie wywołanie: ten sam klient, nowy klient, po odmowie, po błędzie | odmowa, zero ramek | `tools/cdp.test.mjs` |
| REQ-17 | po kliknięciu adres spoza listy, także `/` | `error profile-gate`, `left-paths` | test Node z fałszywym serwerem CDP |

Verify: Na bieżącej maszynie (zapisz jej nazwę w planie) nowe testy są czerwone na starej logice (czerwona asercja, nie błąd importu); `node --test` dla `tools/drift-probe-*.test.mjs` i `tools/cdp.test.mjs` zielony; w `web/` po `npm run contracts` i `npm run build:shell` zielone `npm run typecheck` i `npm run test:edge`; `tools/live-run.ps1 -SelfTest` zielony. Pełną bramkę uruchamia Backlog Lead przed scaleniem. Żywe punkty (bieg sondy i pomiaru na koncie): `not-applicable`, `live checks off`. Żaden agent nie uruchamia sondy ani pomiaru na koncie; o powtórce pomiaru decyduje użytkownik.

## References

- parent — brak (backlog)
- code — tools/drift-probe-capture.mjs (`captureOrder`, `stepVerdict`, `checkMeasureConfig`, `devicesFacts`, `occupiesScreen`)
- code — tools/cdp.mjs (tryb `account-read`, `ACCOUNT_READ_COMMANDS`)
- config — tools/drift-probe.config.json (`devicesPath`, `devicesMarkers`)
- fixture — web/page/drivers/netflix/fixtures/profiles.html
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-19, AD-23
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-544, DW-567, DW-528

## Notes

- Decision (użytkownik, przez Program Leada, 2026-12-27): sonda i pomiar mogą zrobić dokładnie jedno kliknięcie, tylko w kafelek profilu, w pierwszy profil na liście. Bez odtwarzania, bez wpisywania tekstu, bez zmian na koncie.
- Decision (2026-12-27 (auto), Sofia): build czeka, aż zmiana AD-19 i AD-23 z 2026-12-27 (zlecił ją Initiative Lead `03937a45`) będzie na `master`. Pilnuje tego Backlog Lead. Spełnione 2026-12-27: merge `35810cb8`; ticket dopasowany do AD (auto), Backlog Lead, z tekstów Winstona.
- Decision (2026-12-27 (auto), Winston, AD-23): źródłem `profiles.html` jest brama z kroku `browse`. Bieg bez żadnej bramy zachowuje dzisiejszy wynik kroku `profiles`.
- Decision (2026-12-27 (auto), Sofia): dowodem znacznika aktywności jest wiersz z tym znacznikiem na przeczytanej stronie (REQ-12). Znacznika aktywności nikt jeszcze nie widział na prawdziwej stronie, więc ticket go nie zmienia.
- Decision (2026-12-27 (auto), Sofia): wpisy DW zostają `open`. DW-567: ticket poprawia rozpoznanie bieżącego urządzenia; otwarte do pomiaru użytkownika: ścieżka, wiersze, oba znaczniki i reguła `occupiesScreen` na prawdziwej stronie. DW-544: ticket omija `/ProfilesGate` po wyborze profilu; otwarte: bieg bez bramy, `settled` i przedrostki języka.
- Decision (2026-12-27 (auto), Sofia): ryzyko medium, bo narzędzie klika na prawdziwym koncie. `hitl: false`.
- Assumption: postać znacznika bieżącego urządzenia pochodzi od Program Leada; ta sesja i build nie czytają zrzutu. Sprawdzi ją pomiar użytkownika.
- Pomiar nie jest warunkiem okna ani rejestracji zadania. Powtórka ma sens tylko dla `allowLocked`: raz, z `-AllowLocked`, przy zablokowanej sesji. Decyduje o niej użytkownik i usuwa wtedy `measure.done` (AD-23, „Pomiar ekranów”).
- Licznik kliknięcia to stan modułu. Każdy przypadek z kliknięciem potrzebuje świeżej instancji modułu albo osobnego procesu.
- `deferred-work.md` jest plikiem wspólnym: build dopisuje tylko swoje linie `Update`.
