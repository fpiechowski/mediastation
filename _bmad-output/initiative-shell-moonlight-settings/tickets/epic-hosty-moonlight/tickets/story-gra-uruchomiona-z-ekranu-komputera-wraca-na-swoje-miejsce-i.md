---
id: 6
type: story
title: "Gra uruchomiona z ekranu komputera wraca na swoje miejsce i mówi, jak się skończyła"
parent: epic-hosty-moonlight
covers: [E03-REQ-13, E03-REQ-14, E03-REQ-15, E03-REQ-23]
okrs: [OKR-2]
invariants: [INV-4, INV-5, INV-8]
after: [4, 5, '1.5']
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-210"
remote: "nimbalyst://MED-210"
tracker_status: in-progress
---

# Gra uruchomiona z ekranu komputera wraca na swoje miejsce i mówi, jak się skończyła

## Description

To serce drogi z pilota do gry.

- **Sesja:** jeden stały wpis `moonlight-session` ze zmiennym celem.
- **Koniec:** czysta funkcja w Core ocenia kod wyjścia, okno strumienia i stan komputera.

## Requirements

- **E03-REQ-13 (OKR-2) — Start:** WHEN użytkownik naciśnie OK na grze i nic nie działa, MediaStation shall pokazać „Uruchamiam…” i uruchomić `stream` na pełnym ekranie.
- **E03-REQ-13 — Świeży stan:** WHEN użytkownik uruchamia grę, Orchestrator shall czekać na stan komputera najwyżej 2 s; IF komputer jest wyłączony albo bez pary, THEN shall nie uruchamiać klienta i pokazać komunikat.
- **E03-REQ-13 — Powrót do gry:** WHEN użytkownik wybierze grę, która już działa, albo „Wróć do gry”, MediaStation shall wrócić do niej bez dialogu.
- **E03-REQ-13 — Home:** WHEN użytkownik naciśnie Home w trakcie gry, MediaStation shall pokazać ekran główny z fokusem na kafelku, z którego gra ruszyła, i wyciszyć grę.
- **E03-REQ-14 — Wynik końca:** WHEN klient się skończy albo okno strumienia zniknie na 3 s, MediaStation shall spytać komputer o stan i wybrać `ended`, `disconnected`, `lost` albo `startFailed` według tabeli AD-30; odczyt sprzed tego zdarzenia shall się nie liczyć.
- **E03-REQ-14 — Miejsce powrotu:** WHEN sesja na pierwszym planie się skończy, MediaStation shall wrócić na ekran i pozycję, z których gra ruszyła.
- **E03-REQ-14 — Zerwanie i nieudany start:** IF wynik to `lost` albo `startFailed`, THEN pasek sesji shall pokazać komunikat i przycisk ponowienia.
- **E03-REQ-14 — Bez okna Qt:** WHEN sesja dostanie wynik, host shall zamknąć klienta, który jeszcze żyje.
- **E03-REQ-15 — Klient sesji:** WHEN użytkownik uruchamia grę, a klient sesji Moonlight żyje i nie jest to powrót do jego gry, MediaStation shall najpierw zamknąć go bez `quit` i czekać na jego koniec.
- **E03-REQ-15 — Nieudane zamknięcie:** IF zamknięcie przekroczy termin `Stopping`, THEN MediaStation shall nie uruchamiać nowego klienta, dać poprzedniemu wpisowi `Failed`, a grze `gameResult{ ok: false, errorCode: appCloseFailed }`.
- **E03-REQ-15 — Home w czasie czekania:** WHEN użytkownik naciśnie Home przed `ProcessExited` poprzedniego klienta, Orchestrator shall anulować start.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a pasek sesji shall być ostry przy skali 1, 1,5 i 3.
- **E03-REQ-14 — Otwórz Moonlight:** IF wynik to `startFailed`, THEN pasek shall mieć obok ponowienia „Otwórz Moonlight”.
- **E03-REQ-13 — Pasek sesji:** WHILE na komputerze działa gra, a pasek nie pokazuje komunikatu nieudanego startu, ekran komputera shall pokazywać pasek z fokusem na „Wróć do gry”.
- **E03-REQ-13 — Gra w tle:** WHILE gra z MediaStation jest w tle, kafelek komputera shall pokazywać „W tle · <gra>”, a przy `gameEnded` „W tle · wyciszony” bez nazwy gry.
- **E03-REQ-13 — Własna gra przy `unknown`:** WHILE MediaStation rozłączyła grę, którą sama uruchomiła, i stan to `unknown`, MediaStation shall pokazywać ją jako „W grze”; przy `noneOwn` shall jej nie pokazywać.
- **E03-REQ-13 — Ukrycie komputera:** WHEN użytkownik potwierdzi w dialogu ukrycie komputera z grą w tle, MediaStation shall tylko ją rozłączyć.
- **E03-REQ-14 — Żywy klient:** WHILE klient żyje i ma okno strumienia, także zminimalizowane, MediaStation shall utrzymać sesję przy każdym stanie komputera i nie zamykać klienta z powodu `none` ani `noneOwn`.
- **E03-REQ-14 — Znacznik `gameEnded`:** WHEN odczyt, który zaczął się po pokazaniu okna strumienia, poda `none`, `noneOwn` albo inną grę, Core shall ustawić `gameEnded` w `moonlight` i w snapshocie; gra tej sesji shall go cofnąć, a `unknown` i brak odpowiedzi shall go nie zmieniać.
- **E03-REQ-13 — Pasek bez gry:** WHILE sesja jest w tle i ma `gameEnded`, pasek shall pokazywać ikonę komputera z `host-tile` (`computer`) zamiast pada, „Obraz z tego komputera jest w tle” i [Wróć do obrazu] z fokusem.
- **E03-REQ-13 — OK na grze sesji:** WHEN użytkownik wybierze grę żywej sesji, MediaStation shall wrócić do jej okna bez odczytu stanu i bez nowego klienta; IF sesja ma `gameEnded`, THEN shall uruchomić grę od nowa według tabeli „Przed startem”, a gdy świeży stan to znowu ta gra, wrócić do okna.
- **E03-REQ-14 — Pierwszeństwo komunikatu (UX-47):** WHILE `lastOutcome` ma `hostId` tego komputera i `outcome` `startFailed`, pasek shall pokazywać „Nie udało się połączyć z grą”, [Spróbuj ponownie] z fokusem startowym i [Otwórz Moonlight] zamiast „Działa: <gra>”.
- **E03-REQ-14 — Inna gra w `lastOutcome` (UX-47):** WHILE `outcome` to `startFailed`, ostatnia odpowiedź komputera to `game` innej gry, a jej nazwa jest znana, Core shall podawać tę nazwę w `lastOutcome.otherGameTitle`; w każdym innym razie pole shall mieć `null`.
- **E03-REQ-14 — Drugie zdanie (UX-47):** WHILE pasek pokazuje ten komunikat, a `lastOutcome.otherGameTitle` nie jest `null`, pasek shall mieć pod komunikatem „Na tym komputerze działa <gra>.” z tą nazwą.
- **E03-REQ-14 — Długa nazwa (UX-47):** IF nazwa innej gry nie mieści się w drugim zdaniu, THEN pasek shall skrócić samą nazwę wielokropkiem i pokazać resztę zdania w całości.
- **E03-REQ-14 — Koniec drugiego zdania (UX-47):** WHEN `lastOutcome.otherGameTitle` zmieni się na `null`, Shell shall usunąć tylko drugie zdanie, a komunikat, przyciski, fokus i miejsce siatki shall zostać bez zmian.
- **E03-REQ-14 — Koniec `lastOutcome` (UX-47):** WHEN Core wysyła `StartApp` następnej gry, Core shall usunąć `lastOutcome`; prośba bez tego startu shall go zostawić bez zmian.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-14 | każdy wiersz tabeli AD-30 | nazwany wynik i skutek | test tabel |
| E03-REQ-13 | start, Home, powrót; komputer wyłączony | fokus i wyciszenie; brak procesu | Orchestrator |
| E03-REQ-15 | nowy start przy żywym kliencie sesji; termin `Stopping` | `StartApp` dopiero po `ProcessExited`, bez `quit`; po terminie bez `StartApp` | Orchestrator z fałszywymi portami |
| E03-REQ-14 | `lost` i `startFailed` | komunikat i przycisk | L3 |
| E03-REQ-14 | sesja w tle, trzy rundy `none`, potem koniec procesu | brak `StopApp`; wynik z odczytu po końcu | Orchestrator |
| E03-REQ-14 | `none` sprzed startu i szybki Home; rundy `none`, `unknown`, gra sesji | `gameEnded`: `false`, `true`, `true`, `false` | Orchestrator |
| E03-REQ-14 | gra na pierwszym planie przez 60 s sztucznego czasu | zero odczytów stanu | Orchestrator |
| E03-REQ-13 | OK na grze sesji z `gameEnded` i bez niego | nowy start; powrót do okna | Orchestrator |
| E03-REQ-13 | pasek i kafelek komputera przy `gameEnded`, `pl` i `en` | teksty bez nazwy gry | L3 |
| E03-REQ-14 | `noneOwn` przed startem, w tle i po końcu sesji | `stream`; `gameEnded: true`; `ended` | Orchestrator |
| E03-REQ-14 | `startFailed`, potem kolejne odpowiedzi: inna gra, `none`, `noneOwn`, `unknown`, brak odpowiedzi, ta sama gra, gra bez nazwy, znowu inna gra | `otherGameTitle`: nazwa, sześć razy `null`, nazwa | Orchestrator |
| E03-REQ-14 | `lost`, a komputer podaje inną grę | `otherGameTitle` to `null` | Orchestrator |
| E03-REQ-14 | `startFailed` z nazwą i z `null` w `otherGameTitle`; `pl` i `en` | komunikat zawsze, drugie zdanie tylko z nazwą; fokus na „Spróbuj ponownie”; brak „Wróć do gry” i „Zakończ grę” | L3 |
| E03-REQ-14 | `otherGameTitle`: nazwa, `null`, nazwa | znika i wraca tylko drugie zdanie; fokus i siatka bez ruchu | L3 |
| E03-REQ-14 | `startFailed`, potem następny start gry | `lastOutcome` znika w kroku z `StartApp` | Orchestrator |
| E03-REQ-14 | `moonlight` z pustym `otherGameTitle` | jawne `null` | `CoreMessageContractTests` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: start, rozłączenie i koniec gry na Vibepollo; kody wyjścia klienta i czas 3 s.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#uruchomienie-powrót-i-koniec-gry
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nieznany-stan-gry
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-30, AD-10, AD-15, AD-26)

## Notes

- Fakt (2026-12-27, raport sondy, UM760): klient kończy się kodem 0 po rozłączeniu (starty 1, 2 i 4) i po zamknięciu gry (starty 3 i 5). Kod wyjścia nie odróżnia tych dwóch końców, a wynik nazywa stan komputera (AD-30).
- Argument hosta to uuid. `stream` go przyjmuje (AD-29, „Fakty z sondy”).
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że koniec sesji z `unknown` nigdy nie wysyła `quit`.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): po AD-30 `gameEnded` bilet był za duży. Regułę jednego klienta poza sesją (kafelek programu, dawny wpis, adopcję po restarcie i obcego klienta, DW-308) buduje bilet 3.12 po tym bilecie.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Skutki `noneOwn`: AD-29 „Cudza gra na Vibepollo”. Gdy bilet 3.3 nie jest zbudowany, nikt nie podaje tej wartości.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13 dodał `noneOwn` do kryteriów `E03-REQ-13` i `E03-REQ-14` oraz wiersz w `Verification`.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-14 i UX-47 dodały kryteria `E03-REQ-14` o komunikacie nieudanego startu i innej grze, zmieniły `E03-REQ-13` „Pasek sesji” i dodały wiersze w `Verification` (AD-26, AD-30 „Inna gra po nieudanym starcie”).
