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
tracker_status: backlog
---

# Sonda dryfu i pomiar ekranów przechodzą bramę profili jednym kliknięciem

## Description

Priorytet średni (P2), 2026-12-27 (auto). Zlecił Program Lead.

Nocna sonda dryfu i pomiar ekranów (`tools/drift-probe-capture.mjs`, z `--measure` i bez) mają przejść bramę profili Netflix. Dziś bieg staje na bramie: `capture unexpected-screen: screen browse: the page is the profile gate` (runId `20261227T200329Z-2afc52`, sha `9fd00e13`, ran on ALDER). Edge startuje na nowej kopii profilu, więc brama może stanąć na pierwszym kroku każdego biegu.

Co się zmienia:

- **Kliknięcie.** Gdy strona jest bramą, narzędzie robi jedno kliknięcie w pierwszy kafelek profilu i idzie dalej. Najwyżej jedno kliknięcie na cały bieg.
- **Krok `profiles`.** Ma dowieść, że bieg dostał prawdziwy HTML bramy profili. Tylko wtedy ocena offline sprawdza bramę.
- **Pomiar.** Znacznik bieżącego urządzenia pasuje do prawdziwej postaci. Brak dowodu aktywności daje `unknown`.

Mechanizm kliknięcia i dozwolone polecenia CDP i adresy: **według AD-19 i AD-23 po zmianie z 2026-12-27**.

## Requirements

- **REQ-01 — Jedno kliknięcie:** WHEN strona kroku jest bramą profili i bieg jeszcze nie kliknął, narzędzie shall zrobić jedno kliknięcie w pierwszy w kolejności dokumentu kafelek profilu (`data-uia` z przedrostkiem `profile-selector+tile-`).
- **REQ-02 — Ciąg dalszy:** WHEN brama zniknie po kliknięciu, narzędzie shall dokończyć ten krok i następne kroki, a zrzut kroku shall być ekranem, którego krok oczekuje.
- **REQ-03 — Bez bramy:** WHILE żadna strona biegu nie jest bramą, narzędzie shall nie wysłać żadnego polecenia `Input.*`.
- **REQ-04 — Tylko kafelek:** Narzędzie shall nie klikać `profile-selector+add`, `profile-gate-screen+manage` ani żadnego innego elementu poza kafelkiem profilu.
- **REQ-05 — Brak kafelka:** IF brama nie ma kafelka profilu, THEN narzędzie shall zakończyć bieg jawnym `error` bez kliknięcia.
- **REQ-06 — Brama zostaje:** IF po kliknięciu brama zostaje, THEN narzędzie shall zakończyć bieg jawnym `error` bez drugiego kliknięcia.
- **REQ-07 — Brama wraca:** IF brama staje na dalszym kroku innym niż `profiles`, THEN narzędzie shall zakończyć bieg jawnym `error` bez drugiego kliknięcia.
- **REQ-08 — PIN i inny ekran:** IF po kliknięciu strona pyta o PIN albo nie jest ekranem kroku, THEN narzędzie shall zakończyć bieg jawnym `error` bez wpisywania tekstu i bez następnego kliknięcia.
- **REQ-09 — Krok `profiles`:** WHEN bieg dostał bramę, bieg shall zapisać jej HTML jako zrzut ekranu `profiles` pod nazwą z `screens.json` i nie dać `error` tylko dlatego, że `/ProfilesGate` po wyborze profilu odsyła na `/browse`.
- **REQ-10 — Nigdy brama w cudzym pliku:** Narzędzie shall nie zapisać HTML bramy pod nazwą ekranu innego niż `profiles`.
- **REQ-11 — Bieżące urządzenie:** WHEN wiersz urządzenia ma `data-uia` w postaci `device-list+<model>+current-device-badge+ANNOUNCE`, pomiar shall uznać ten wiersz za bieżące urządzenie dla każdego `<model>`, także ze spacją.
- **REQ-12 — Aktywność bez dowodu:** IF żaden wiersz strony urządzeń nie ma znacznika aktywności, THEN pomiar shall dać `occupiesScreen: unknown`, nigdy `no`.
- **REQ-13 — Prywatność:** Wynik, log i `detail` shall nie zawierać nazwy profilu ani id kafelka.
- **REQ-14 — Tylko dozwolone wejście:** Klient `account-read` shall odrzucić przed wysłaniem każde `Input.*` i każde inne polecenie, którego nie dopuszcza AD-19 po zmianie z 2026-12-27.
- **REQ-15 — Wpisy DW:** WHEN ticket się kończy, build shall dopisać do DW-567 i DW-544 linię `Update` z datą, dowodem i odnośnikiem do backlog-65; oba wpisy shall zostać `open` (podział w Notes).

## Invariants & Boundaries

- Must not change: bieg bez otwarcia `/watch`, bez odtwarzania, bez wpisywania tekstu, bez logowania i wylogowania, bez zmian na koncie; reguły trybów `fixture` i `account-manual`; kody wyjścia i słowa `result` przechwytywania; plan sondy bez ścieżki urządzeń; usuwanie kopii profilu po biegu.
- Poza ticketem: części DW-544 o `settled` i o przedrostkach języka (kliknięcie ich nie wymaga), DW-549, zmiana tekstu AD (Winston), rejestracja zadania nocnego, `src/`, `web/` poza fixture bramy, gdy test go potrzebuje.
- Zakaz: nie otwieraj i nie kopiuj zrzutów z `%LOCALAPPDATA%\MediaStation\drift-probe\` do repo, do planu ani do handoffu. Mają nazwy profili (`unexpected-browse.html`). Fixture i testy nie mają danych konta.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| REQ-01, REQ-02, REQ-09 | brama na pierwszym kroku, potem ekrany | jedno kliknięcie w pierwszy kafelek, `captured`, `profiles.html` to brama | test Node z fixture bramy i fałszywym serwerem CDP |
| REQ-03 | bieg bez bramy | zero `Input.*` | jak wyżej |
| REQ-04, REQ-05 | brama z `+add` i `+manage`, bez kafelka | `error`, zero kliknięć | jak wyżej |
| REQ-06, REQ-07 | brama zostaje; brama wraca | `error`, razem jedno kliknięcie | jak wyżej |
| REQ-08 | po kliknięciu ekran PIN (syntetyczny) | `error`, jedno kliknięcie, zero tekstu | jak wyżej |
| REQ-09 | `/ProfilesGate` odsyła na `/browse` po kliknięciu | `captured` | jak wyżej |
| REQ-10 | przypadki `error` wyżej | żaden plik `browse.html` ani inny ekran nie ma bramy | jak wyżej |
| REQ-11, REQ-12 | syntetyczna strona urządzeń; model ze spacją; brak znacznika aktywności | `currentRows: 1`; `unknown` | test Node `devicesFacts` i `occupiesScreen` |
| REQ-13 | przypadki wyżej z nazwami i id w fixture testu | brak nazw i id w wyniku i `detail` | asercja na całym wyjściu |
| REQ-14 | inne `Input.*`, cel inny niż dozwolony przez AD | klient odrzuca przed wysłaniem | `tools/cdp.test.mjs` |

Verify: Na bieżącej maszynie (zapisz jej nazwę w planie) nowe testy są czerwone na starej logice (czerwona asercja, nie błąd importu); `node --test` dla `tools/drift-probe-*.test.mjs` i `tools/cdp.test.mjs` zielony; `tools/live-run.ps1 -SelfTest` zielony. Pełną bramkę uruchamia Backlog Lead przed scaleniem. Żywe punkty (bieg sondy i pomiaru na koncie): `not-applicable`, `live checks off`. Żaden agent nie uruchamia sondy ani pomiaru na koncie; pomiar powtarza użytkownik po scaleniu.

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
- Decision (2026-12-27 (auto), Sofia): build czeka, aż zmiana AD-19 i AD-23 z 2026-12-27 (zlecił ją Initiative Lead `03937a45`) będzie na `master`. Pilnuje tego Backlog Lead.
- Decision (2026-12-27 (auto), Sofia): krok `profiles` dowodzi prawdziwego HTML bramy. Czy to brama z pierwszego kroku, czy z `/ProfilesGate`, i jaka jest kolejność kroków (DW-528), wybiera build. Bieg bez żadnej bramy zachowuje dzisiejszy wynik kroku `profiles`.
- Decision (2026-12-27 (auto), Sofia): dowodem znacznika aktywności jest wiersz z tym znacznikiem na przeczytanej stronie (REQ-12). Znacznika aktywności nikt jeszcze nie widział na prawdziwej stronie, więc ticket go nie zmienia.
- Decision (2026-12-27 (auto), Sofia): wpisy DW zostają `open`. DW-567: ticket poprawia rozpoznanie bieżącego urządzenia; otwarte do pomiaru użytkownika: ścieżka, wiersze, oba znaczniki i reguła `occupiesScreen` na prawdziwej stronie. DW-544: ticket obsługuje w kodzie część o `/ProfilesGate` po wyborze profilu; otwarte: dowód tej części na koncie, bieg bez bramy, `settled` i przedrostki języka.
- Decision (2026-12-27 (auto), Sofia): ryzyko medium, bo narzędzie klika na prawdziwym koncie. `hitl: false`.
- Assumption: postać znacznika bieżącego urządzenia pochodzi od Program Leada; ta sesja i build nie czytają zrzutu. Sprawdzi ją pomiar użytkownika.
- Po scaleniu pomiar powtarza użytkownik. Gdy istnieje `measure.done` po nieudanym biegu, usuwa go przed pomiarem (AD-23, „Pomiar ekranów”).
- `deferred-work.md` jest plikiem wspólnym: build dopisuje tylko swoje linie `Update`.
