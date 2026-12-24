---
id: 7
type: story
title: "Użytkownik wpisuje z pilota imię w powitaniu i nazwę kafelka"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-09, E01-REQ-10, E01-REQ-11, E01-REQ-12, E01-REQ-14, E01-REQ-17, E01-REQ-18]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
after: [6]
refined: true
hitl: false
risk: high
tracker_id: "MED-193"
remote: "nimbalyst://MED-193"
tracker_status: in-progress
---

# Użytkownik wpisuje z pilota imię w powitaniu i nazwę kafelka

## Description

Użytkownik pisze z pilota w polach MediaStation tą samą klawiaturą ekranową, co w Netfliksie (AD-27).

- **Pola:** „Imię w powitaniu” w nowej sekcji Ogólne i „Nazwa” na stronie kafelka.
- **Droga tekstu:** cel `shell(field)`, poza kolejką Orchestratora i poza logiem.

## Requirements

- **E01-REQ-12 — Otwarcie:** WHEN użytkownik naciśnie OK na wierszu tekstowym, MediaStation shall zmienić wiersz w pole i otworzyć klawiaturę ekranową z celem `shell`.
- **E01-REQ-12 — Widoczny wiersz:** WHILE klawiatura jest otwarta, Shell shall przewinąć ekran tak, żeby edytowany wiersz stał cały nad klawiaturą.
- **E01-REQ-14 — Klik przy klawiaturze:** WHILE klawiatura jest otwarta, lewy klik shall działać tylko na jej klawiszach i w edytowanym polu.
- **E01-REQ-09 — Sekcja Ogólne:** Shell shall pokazywać na liście sekcji „Ogólne” z wierszem „Imię w powitaniu”.
- **E01-REQ-12 — Gotowe:** WHEN użytkownik naciśnie „Gotowe”, MediaStation shall sprawdzić wartość i zapisać ją, a klawiatura shall zostać otwarta do wyniku zapisu.
- **E01-REQ-12 — Udany zapis:** WHEN przyjdzie `PreferencesChanged` przy otwartej klawiaturze, MediaStation shall wysłać `textResult{ ok: true }`, a potem zamknąć klawiaturę z `accepted`.
- **E01-REQ-12 — W czasie zapisu:** WHILE zapis trwa, Orchestrator shall pomijać kolejne „Gotowe” z tym samym `showId`.
- **E01-REQ-12 — Drugie otwarcie:** WHEN użytkownik otworzy pole jeszcze raz w czasie zapisu i naciśnie „Gotowe”, MediaStation shall zapisać tę wartość osobno i dać jej własny wynik.
- **E01-REQ-12 — Zamknięcie w czasie zapisu:** IF klawiatura zamknie się w czasie zapisu (Wstecz, Klawiatura, Home, wybudzenie, okno na wierzchu), THEN MediaStation shall dokończyć zapis.
- **E01-REQ-18 — Wiadomość z wynikiem:** WHEN wynik zapisu przyjdzie po zamknięciu klawiatury z jego `showId`, MediaStation shall wysłać jeden `settingResult{ changeId, ok, errorCode? }` z `changeId` z `commitText`, bez `textResult`, także po udanym zapisie.
- **E01-REQ-12 — Cofnięcie:** WHEN klawiatura zamknie się przez Wstecz, przycisk Klawiatura, Home, wybudzenie albo okno na wierzchu, Shell shall przywrócić poprzedni tekst.
- **E01-REQ-12 — Błąd:** IF wartość jest niepoprawna, THEN MediaStation shall zostawić tekst i klawiaturę i pokazać błąd w miejscu nazwy pola.
- **E01-REQ-18 — Błąd zapisu:** IF zapis się nie uda (`PreferencesWriteFailed`) przy otwartej klawiaturze, THEN MediaStation shall wysłać `textResult{ ok: false }`, zostawić klawiaturę i wpisany tekst i pokazać „Nie udało się zapisać. Spróbuj jeszcze raz.”; po Wstecz wraca poprzedni tekst.
- **E01-REQ-18 — Błąd zapisu po zamknięciu:** IF `settingResult{ ok: false }` przyjdzie przy otwartych ustawieniach, THEN Shell shall pokazać poprzednią wartość i „Nie udało się zapisać. Spróbuj jeszcze raz.” w nagłówku.
- **E01-REQ-18 — Ustawienia zamknięte:** WHILE ekran ustawień jest zamknięty, Shell shall nie pokazywać linii o wyniku zapisu.
- **E01-REQ-18 — Ekran główny:** WHILE ekran ustawień jest zamknięty, Shell shall pokazywać na ekranie głównym wartość z pliku.
- **E01-REQ-12 — textClose:** WHEN klawiatura z celem `shell` się zamknie, MediaStation shall wysłać `textClose{ showId, reason }`: `accepted` tylko po udanym zapisie, a `cancelled` w każdym innym przypadku.
- **E01-REQ-12 — Home:** WHEN użytkownik naciśnie Home przy otwartej klawiaturze, MediaStation shall zamknąć ją z `cancelled` i przejść na ekran główny.
- **E01-REQ-18 — Zapisano:** WHEN zapis wpisanej wartości się uda przy otwartych ustawieniach, Shell shall pokazać „Zapisano” przez 3 s.
- **E01-REQ-12 — Brak odpowiedzi:** IF Shell nie odpowie na `textFinish` w 1 s, THEN Orchestrator shall zamknąć klawiaturę jak przy Wstecz.
- **E01-REQ-12 — Prywatność:** MediaStation shall logować tylko `field`, długość i wynik, nigdy wartość.
- **E01-REQ-12 — Rząd znaków:** WHERE cel to `shell`, panel shall mieć dodatkowy rząd `name` z `Aa`; klawiatura nad innymi celami shall zostać bez zmian.
- **E01-REQ-12 — Fizyczna klawiatura:** WHEN użytkownik wpisze pierwszy znak fizyczną klawiaturą, panel shall postawić fokus na „Gotowe”.
- **E01-REQ-11 (OKR-1) — Imię:** MediaStation shall przyjąć imię do 20 znaków i pokazać je w powitaniu; puste imię shall znaczyć „Bez imienia”.
- **E01-REQ-10 (OKR-1) — Nazwa kafelka:** MediaStation shall przyjąć nazwę do 40 znaków; pusta shall przywrócić domyślną, a za długa na kafelku shall kończyć się wielokropkiem.
- **E01-REQ-17 — Ostrość klawiatury:** Testy shall zapisać obraz panelu OSK z `RenderTargetBitmap` przy skali 1, 1,5 i 3.
- **E01-REQ-11 — Bez restartu:** WHEN użytkownik zatwierdzi zmianę imienia albo nazwy kafelka, MediaStation shall zastosować zmianę bez restartu MediaStation i bez widoku pulpitu (AD-25).
- **UX-13 — Kursor po ruchu:** WHEN mysz się poruszy, Shell shall pokazać kursor.
- **UX-13 — Kursor w bezruchu:** WHEN od ostatniego ruchu myszy miną 3 s, Shell shall ukryć kursor.

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-2` (te same panele w kreatorze), `INV-8`
- Must not change: klawiatura nad Netflixem i nad oknami obcych aplikacji.
- Poza biletem: pole adresu i formularz nowego kafelka (epic-wlasne-kafelki).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-12 | `textInsert`, `textDelete`, `textInsert` | tekst w polu w tej kolejności | Core, most |
| E01-REQ-18 | „Gotowe” przy błędzie dysku | klawiatura i tekst zostają, komunikat błędu, stara wartość w pliku | Core, reducer |
| E01-REQ-12 | „Gotowe” przed `PreferencesChanged`, potem drugie „Gotowe” | brak `HideOsk` i `textClose`, jeden zapis; po sukcesie `textResult{ ok: true }`, potem `accepted` | Orchestrator z fałszywymi portami |
| E01-REQ-12 | po `PreferencesWriteFailed` drugie „Gotowe” | drugi zapis | Orchestrator |
| E01-REQ-12 | Wstecz w czasie zapisu, potem udany zapis | `textClose{ cancelled }`, bez `textResult`, poprzedni tekst, potem nowa wartość w `settings`, jeden `settingResult{ ok: true }` i „Zapisano” | Orchestrator, reducer Shella |
| E01-REQ-12 | niepoprawna wartość i „Gotowe” | `textResult{ ok: false, errorCode }`, klawiatura i tekst zostają, brak zapisu | Core |
| E01-REQ-12 | zamknięcie przez Klawiaturę, Home, wybudzenie, okno na wierzchu | `textClose{ cancelled }`; po Home ekran główny | Orchestrator |
| E01-REQ-18 | Wstecz w czasie zapisu, potem `PreferencesWriteFailed` | jeden `settingResult{ ok: false }`, bez `textResult`; stara wartość i komunikat błędu w nagłówku | Orchestrator, reducer Shella |
| E01-REQ-18 | Home w czasie zapisu, potem wynik: udany i nieudany | brak linii o wyniku, także po nowym `focusRequest`; ekran główny ma wartość z pliku | reducer Shella |
| E01-REQ-12 | „Gotowe”, Wstecz, to samo pole otwarte drugi raz w czasie zapisu, „Gotowe” | dwa zapisy i dwa osobne wyniki; `commitText` ze starszym `showId` bez zapisu i bez wyniku | Orchestrator z fałszywymi portami |
| E01-REQ-12 | spóźnione `showId` | pominięte po obu stronach | Core |
| E01-REQ-12 | wpisanie i „Gotowe” | żaden wpis logu nie ma wartości | test logu i refleksji (AD-16) |
| E01-REQ-11 | puste imię; nazwa z 40 znakami | powitanie bez imienia; nazwa z wielokropkiem | Shell, L3 |
| E01-REQ-17 | panel z rzędem `name` | trzy obrazy, rząd widoczny | test WPF na wątku STA, bez pokazanego okna i bez cechy `Desktop` |
| UX-13 | ruch myszy, potem 2999 ms i 3000 ms bez ruchu (fałszywe timery) | po 2999 ms kursor widoczny, po 3000 ms ukryty; na starym kodzie (2 s) pierwsza asercja jest czerwona | `npm test` w `web/` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki obrazów w trzech skalach. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: pisanie pilotem w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#wpisywanie-tekstu
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#sekcja-ogólne
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#foundation, wiersz „Kursor”
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26 „Wynik zmiany”, AD-27, AD-9, AD-16)

## Notes

- Obraz z `RenderTargetBitmap` powstaje z drzewa wizualnego panelu na wątku STA, bez pokazanego okna (AD-26). Gdy to się nie uda, budowa kończy się `blocked`.
- Decision (2026-12-24 (auto), Sofia): bilet znaczy zbudowane punkty AD-27 (bez formularza nowego kafelka) i poprawia „Zmiany” w AD-2 i AD-9, których dotyczy.
- Decision (2026-12-24 (auto), Winston i Initiative lead, zapisała Sofia): spór o źródła (E01-REQ-18 a AD-26 i AD-27) jest zamknięty. Po zamknięciu klawiatury wynik zapisu niesie `settingResult` (AD-27, krok 6), a przy zamkniętych ustawieniach nie ma linii (węższy E01-REQ-18 w epice).
- Decision (2026-12-24 (auto), Initiative lead, zapisała Sofia): kursor w shellu znika po 3 s bez ruchu, jak mówi EXPERIENCE (UX-13, wiersz „Kursor”). `web/shell/src/main.tsx` ma dziś 2 s. Wygrywa EXPERIENCE i ten bilet to poprawia.
- Plan testu kursora: czas siedzi w `main.tsx`, który rejestruje nasłuch przy imporcie. Czerwona asercja idzie przez ten import w jsdom z `#root` albo przez mały moduł, którego zaślepka z 2 s stoi na bazie (nie błąd kompilacji).
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że cele `web` i `foreground` dostają ten sam model panelu co przed biletem.
