---
title: 'Sofia: ostateczny Done when epiki i przegląd wpisów 5–9 po pomiarze, UX i architekturze'
type: 'chore'
ticket: '4'
created: '2026-11-28'
status: built
baseline_revision: 'addec069736d1860b130dc74f73d7aac3ad73d42'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md', '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md', '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/story-winston-regua-paska-w-ad-6-i-ad-7-pierwszenstwo-nakadki-dw-2-plan.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Done when epiki jest prowizoryczny (Notes 2026-11-27 (auto)), a wpisy 5–9 mają w opisie otwarte pytania („według EXPERIENCE po wpisie 2”, „AD-6 po wpisie 3”, „zakres może zmienić wpis 4”). Wpisy 13.1–13.3 dały odpowiedzi: tabela pomiaru, W1–W11 i reguła paska w AD-6/AD-7. Bez tego przeglądu wpisy 6–8 budują się bez pola `repeat` (AD-7) i bez sposobu otwarcia paneli najechaniem (AD-6).

**Approach:** Etap dev to sesja Sofii (`bmad-agent-po`), nie `bmad-build-auto` (decyzja Build leada 2026-11-28 (auto)). Sofia zapisuje ostateczny Done when z odnośnikami do reguł W i AD, przegląda w miejscu wpisy 5–9 (te same `id`) i zapisuje każdą decyzję w Notes epiki z datą i `(auto)`.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzona poleceniem z AGENTS.md w planowaniu 2026-11-28. Sesja Sofii sprawdza maszynę jeszcze raz i zapisuje wynik.
- Diff zmienia tylko `tickets/epic-netflix-player/epic-netflix-player.md`, `tickets/epic-netflix-player/tickets/tickets.toml` i ten plan. `build-metrics.jsonl` należy do Ticket leada i nie liczy się do diffu.
- Każdy punkt Done when o zachowaniu na `watch` cytuje regułę EXPERIENCE (W1–W11, tabela kontekstów, J5) albo AD (AD-1, AD-6, AD-7) w brzmieniu po 13.2 i 13.3.
- Każdy nowy albo podzielony wpis ma `hitl = false`, stoi przed wpisem 15 i jest w `after` wpisu 15. Zmienione `after` nie daje cyklu.
- Gdy `repeat` (AD-7) albo `ringRecovered` zmienia kontrakt Core (AD-16), wpis, który go buduje, ma w `verify` `dotnet test`, a Notes nazywają przypisanie.
- Zachowaj CRLF w obu plikach. Proza po polsku według ASD-STE100. Commit po ścieżkach, po angielsku, bez push.

**Never:**
- Nie zmieniaj EXPERIENCE, DESIGN, architektury, `deferred-work.md`, kodu, planów innych wpisów ani pliku bugu 14.
- Nie zmieniaj `id` istniejących wpisów. Nie zmieniaj wpisów 1–4 (zbudowane albo ten) ani 10–14 poza: (a) nazwaniem kształtu `ringRecovered` we wpisie 13, (b) przypisaniem DW-364…DW-368 do wpisu z `after` bez zmiany jego zakresu. Nie ustawiaj `hitl = true`.
- Bez żywego przebiegu, aplikacji i Netflixa. Etap E2E: nie dotyczy (wpis bez kodu, Notes epiki 2026-11-27).

</intent-contract>

## Code Map

- `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/epic-netflix-player.md` -- l. 22–32 `## Done when` (prowizoryczny, punkty 1–7); l. 45–61 `## Notes` (dopisz decyzje na końcu, w stylu istniejących). CRLF.
- `.../tickets/tickets.toml` -- wpisy 5 (l. 82–92), 6 (l. 94–104), 7 (l. 106–116), 8 (l. 118–128), 9 (l. 130–140), 13 (l. 154–164), 15 (l. 178–187). Bardzo długie linie, CRLF; zmieniaj `description` i `verify` w miejscu.
- `ux-mediastation/EXPERIENCE.md` (tylko odczyt) -- l. 204–211 tabela kontekstów; l. 214–249 W1–W11 (tabela W10 l. 233–248); l. 364–375 J5.
- `architecture-mediastation/architecture-mediastation.md` (tylko odczyt) -- l. 197 i 202 (`onAction(key, api, repeat)`), l. 215–217 (Back, ↓ pokazuje pasek), l. 219–234 „Pasek kontrolek na `watch`” (droga, stan, pokazanie i trzymanie, schowanie do 6 s, ruch, OK, suwak, oś czasu, pierwszeństwo), l. 252–258 `actionResult` na pasku i „Faza `repeat`”, l. 265 i 283 fakt `ringRecovered`.
- Plan 13.1 `## Wynik pomiaru` (l. 120–186) i plan 13.3 Implementation Notes punkty 2 i 6, Verification checks „Obserwacje” (tylko odczyt).
- `deferred-work.md` (tylko odczyt) -- DW-364 (l. 3828), DW-365 (l. 3837), DW-366 (l. 3846), DW-367 (l. 3855), DW-368 (l. 3864): nowe wpisy z 13.1, `owner: epic-netflix-player`, bez biletu w Notes (pokrycie rejestru, 2026-11-27).

## Tasks & Acceptance

**Execution:**
- [ ] `epic-netflix-player.md`, `## Done when` -- zastąp akapit „Prowizoryczny …” i punkty 1–7 ostatecznymi; usuń „chyba że wpis 3 ją poprawi” (AD-1 bez zmian, W2). Punkty o `watch` z cytatem reguły: pasek i ruch (W1, W10, AD-6 „Ruch po pasku”), OK i panele (W1, W3, W4, AD-6 „OK na kontrolce”), Back (W5), pierwszeństwo (W6, AD-6 „Pierwszeństwo”), zamknięcie (W7), wyjście (W8), chowanie i `repeat` (W11, AD-6 „Schowanie”, AD-7 „Faza `repeat`”), głośność (W2, W3, AD-6 „Suwak”). Punkty weryfikacji i rejestru zostają, z DW-364…368 w punkcie rejestru -- wymaganie wpisu.
- [ ] `tickets.toml`, wpisy 5–9 -- zamknij otwarte pytania według Design Notes (P1–P5); usuń „po wpisie 2/3” i „zakres może zmienić wpis 4” -- przegląd w miejscu.
- [ ] `tickets.toml`, wpis 13 -- kształt faktu DW-154: `ringRecovered { during: action|tick }`, log `pageRingRecovered` na `info`, rekord w Core, `dotnet test` -- P6.
- [ ] `tickets.toml` -- przypisz DW-364…DW-368 (P7); nowy wpis tylko, gdy żaden wpis nie pasuje, wtedy przed 15 i w `after` wpisu 15.
- [ ] `epic-netflix-player.md`, `## Notes` -- jedna albo kilka linii `Decision (2026-11-28 (auto), Sofia, ticket 13.4, ran on <maszyna>)`: ostateczny Done when, każda zmiana wpisu z powodem, przypisania `repeat`, `ringRecovered`, DW-364…368; wpisy, których nie dzielono ani nie scalano, z powodem.
- [ ] ten plan -- `## Implementation Notes` (maszyna, decyzje, wynik poleceń Verification), `## Auto Run Result`, potem `uv run _bmad/method/scripts/tickets.py --project-root . mark _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player 13.4 built`.

**Acceptance Criteria:**
- Given diff względem `baseline_revision`, when pierwsze polecenie Verification, then wynik jest pusty.
- Given plik epiki, when szukasz „prowizoryczn” w `## Done when`, then nie ma dopasowania, a każdy punkt o `watch` ma co najmniej jeden odnośnik W albo AD.
- Given wpisy 5–9, when szukasz „po wpisie 2”, „po wpisie 3” i „może zmienić wpis 4”, then nie ma dopasowania, a decyzje P1–P5 są w `description` albo `verify` właściwego wpisu.
- Given `tickets.py status` inicjatywy, when czytasz wynik, then nie ma kluczy `problems`, a `unpinned_after`, `undeclared_after` i `order_conflict` są puste.
- Given Notes epiki, when czytasz linie z `ticket 13.4`, then każda zmiana wpisu i każde przypisanie DW-364…368 ma datę, `(auto)` i powód.

## Design Notes

Rekomendacje (P) są punktem startu. Sofia decyduje i zapisuje powód.

- **P1 (5).** Zakres bez zmian. Dodaj odnośnik do AD-6 „Pierwszeństwo (W6)”: nakładka zamyka panel i kończy ruch paska; ↓ przy nakładce nie pokazuje paska (W6).
- **P2 (6).** Dodaj: pole `repeat: bool` w `action` i `onAction(key, api, repeat)` (AD-7 „Faza `repeat`”, D6 planu 13.3) → kontrakt Core, `dotnet test` w `verify` zawsze, nie „gdy wpis zmienia kontrakty”; `repeat` w rzędzie nic nie robi (W11). Pokazanie i trzymanie paska: ruch z przesuniętym punktem co ≤ 1 s, ostatni najpóźniej 2,5 s po klawiszu, ring schodzi najpóźniej 6 s po klawiszu (AD-6 „Schowanie”; obserwacja weryfikacji 13.3). Back na pasku przenosi ring na widoczny przycisk pominięcia (W5). OK na osi czasu pauzuje (W1). Rząd z W10. ↑/↓ między osią a rzędem zostaje w 8.
- **P3 (7).** Panel głośności (otwarcie najechaniem, suwak, Back) zostaje w 8: wpis 8 ma już kontrolkę głośności, a suwak bez panelu nie ma testu. Wpis 7 nazywa to w opisie. Otwarcie paneli odcinków i prędkości najechaniem, dźwięku i napisów `click()`, zamknięcie zdarzeniami opuszczenia (AD-6 „OK na kontrolce”). Panel odcinków: `episode-pane-back`, sezony, odcinki, pełna sekwencja wskaźnika na pozycji (tylko Vitest, `watch-episodes.html`). Pasek nie chowa się przy otwartym panelu (W11). Żywa kontrola mierzy, czy panel otwarty najechaniem stoi przy ruchu paska (AD-6; zapas `click()`).
- **P4 (8).** Dodaj otwarcie panelu głośności najechaniem, bez `click()` i bez zmiany wyciszenia, oraz Back na przycisk (W3, W5, AD-6 „OK na kontrolce”). Zamknij „↑/↓ albo ←/→ (według EXPERIENCE)”: ↑/↓ ±10 % skali od obecnej wartości, 0–100 %, `repeat` powtarza, ←/→ i OK nic nie robią (W3); punkt z geometrii suwaka, `watch-volume.html` (AD-6 „Suwak”). Oś czasu: zaufane `ArrowLeft`/`ArrowRight`, `repeat` powtarza bez przyspieszenia, bez wskaźnika na `timeline-bar` (W11, AD-6 „Oś czasu”). Usuń zdania „kontrolka tylko z klawiaturą …” i „gdy wpis 4 usunie …”: żadna kontrolka nie przyjmuje tylko klawiatury (W10), a zakres się nie zmienia. DW-366 (przeciąganie) zostaje bez pracy, bo AD-6 nie przeciąga: `Update` w 8 albo w sweepie.
- **P5 (9).** Pamięć czyści nowy tytuł i przeładowanie strony (W1). Droga J5 według J5 kroku 2: → przez głośność i następny odcinek do dźwięku i napisów (J5, W1 „Ruch”). `onPause` zdejmuje ring i kończy ruch (AD-6 „Schowanie”, W8).
- **P6 (13).** `ringRecovered { during: action|tick }` wysyła PageRuntime po udanym `recover`, host loguje `pageRingRecovered` na `info` bez Eventu, rekord w Core (AD-7, AD-16); `dotnet test` w `verify` zawsze.
- **P7 (DW-364…368).** Rekomendacja: DW-364, DW-365 (sondy Netflixa) i DW-368 (`node --test tools/` w bramce) do wpisu 12 (narzędzia Netflixa, wspólny klient sond); DW-366 do wpisu 8 (`Update`: AD-6 nie przeciąga); DW-367 (reguła sanitizera fixture'ów) do wpisu 15, bo to odłożone znalezisko przeglądu bez zmiany zachowania (opis wpisu 15). Każdy z `status: done` albo `Update` w `verify` wpisu.
- **Bez podziału i scalania.** Wpisy 6–9 mają po jednym rezultacie, a pomiar nie usunął z zakresu kontrolki z ringiem (W10: każda mierzona kontrolka z ringiem działa; bez ringu tylko −10 s, +10 s, wstecz, zgłoś problem, pełny ekran, których wpisy 6–8 nie mają). Nowy wpis tylko według P7.

## Verification

**Commands:**
- `git diff --stat addec069736d1860b130dc74f73d7aac3ad73d42 -- . ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/epic-netflix-player.md' ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/tickets.toml' ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/story-sofia-ostateczny-done-when-epiki-i-przeglad-wpisow-59-po-pom-plan.md' ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/build-metrics.jsonl'` -- expected: pusty wynik.
- `uv run .agents/skills/bmad-agent-po/scripts/tickets.py --project-root . status _bmad-output/initiative-mediastation-mvp` -- expected: bez klucza `problems`; `unpinned_after`, `undeclared_after`, `order_conflict` puste (stan na `baseline_revision`: wszystkie puste).
- `git grep -n -i "prowizoryczn" -- _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/epic-netflix-player.md` -- expected: tylko linie w `## Notes` (historia), żadnej w `## Done when`.
- `git grep -n -e "po wpisie 2" -e "po wpisie 3" -e "może zmienić wpis 4" -- _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/tickets.toml` -- expected: brak dopasowania w wpisach 5–9 (wpisy 1–4 mogą je mieć).
- `uv run python -c "import sys;[print(p,(b:=open(p,'rb').read()).count(b'\r\n'),b.count(b'\n')) for p in sys.argv[1:]]" <plik epiki> <tickets.toml>` -- expected: obie liczby równe dla każdego pliku; `git diff --stat` pokazuje kilka do kilkunastu linii, nie cały plik.

**Manual checks:**
- Każdy punkt Done when o `watch`: odnośnik W albo AD istnieje w EXPERIENCE albo architekturze (linie z Code Map).

**E2E (fp-e2e stage):**
- Nie dotyczy: wpis bez kodu produktu i bez żywego przebiegu, więc bez aplikacji, maszyny na żywo i Netflixa (Notes epiki 2026-11-27, decyzja Build leada 2026-11-28 (auto)).

## Implementation Notes

2026-11-28, Sofia 13.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md).
- Decyzje (auto) są w Notes epiki, 9 linii `Decision (2026-11-28 (auto), Sofia, ticket 13.4 ...)`: ostateczny Done when (9 punktów z W1–W11 i AD-1/6/7); P1–P5 w `description`/`verify` wpisów 5–9; `repeat` przypisany do wpisu 6 (`dotnet test` zawsze); `ringRecovered` we wpisie 13; DW-364, DW-365, DW-368 do wpisu 12, DW-366 do wpisu 8, DW-367 do wpisu 15; bez podziału i scalania, bez nowych wpisów (więc brak nowych `hitl`).
- Zmiana w prowadzeniu odniesień: wpisy 5–9, 13 nie mają już zwrotów „po wpisie 2/3/4”; `references` wskazują W i AD.
- Wynik poleceń Verification: (1) `git diff --stat` poza trzema dozwolonymi plikami: pusty. (2) `tickets.py status` inicjatywy: bez `problems`, `unpinned_after`, `undeclared_after`, `order_conflict` puste. (3) „prowizoryczn” w epice: tylko w Notes (historia), nie w `## Done when`. (4) „po wpisie 2/3”, „może zmienić wpis 4” we wpisach 5–9: 0 dopasowań. (5) CRLF: epika 72/72, `tickets.toml` 187/187; diff 31 i 42 linie, `tickets.toml` czyta się przez `tomllib`.
- Odnośniki W i AD z Code Map sprawdzone przy pisaniu w EXPERIENCE (W1–W11, J5) i architekturze (AD-6, AD-7).

## Plan Change Log

## Review Triage Log

## Auto Run Result

2026-11-28, Plan 13.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-build-auto` (trasa `full`, `pinned`) zatrzymał się po planowaniu ze statusem `ready-for-dev`. Plan przeszedł bramkę READY FOR DEVELOPMENT. Etap dev to sesja Sofii (`bmad-agent-po`), nie `bmad-build-auto`. Ostrzeżenie `oversized`: plan ma więcej niż 1600 tokenów, bo niesie rekomendacje P1–P7 z odnośnikami do W1–W11 i AD-6/AD-7. Render skilla: `render_skill.py` dał `[WinError 5]` przy publikacji, a ponowienie przez `tools/render-skill-retry.py` przeszło (AGENTS.md). `tickets.py find 13.4` bez folderu dał „no active initiative”; z folderem epiki przeszedł.

2026-11-28, Dev 13.4 (Sofia, `bmad-agent-po`), ran on UM760. Status: gotowe do `built`. Commit zmian dokumentu: `284b5f4` (epika i `tickets.toml`). Dowody w Implementation Notes. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł. Żywa maszyna i Netflix: nie dotyczy (wpis dokumentu, bez kodu produktu). E2E: nie dotyczy.

## Verification checks

2026-11-28 02:42, Verification 13.4, ran on UM760 (MEDIASTATION, F7BSI; sprawdzone poleceniem z AGENTS.md). HEAD `fe6498229c5320d43334a0c3cef99a377aad6b52`. Zmiana jest bez kodu produktu: aplikacja, żywa maszyna, Netflix i E2E nie dotyczą (wpis dokumentu, Notes epiki 2026-11-27). Sprawdzenie przez uruchomienie poleceń i czytanie.

| Scenariusz | Polecenie lub działanie | Wynik | Dowód |
|---|---|---|---|
| Diff tylko w dozwolonych plikach | `git diff --stat addec06 -- . ':(exclude)…'` (4 wyjątki) | pass | kod wyjścia 0, wynik pusty; `git diff --stat addec06` pokazuje 3 pliki: epika (31 linii), plan, `tickets.toml` (42 linie) |
| `tickets.py status` inicjatywy | `uv run .agents/skills/bmad-agent-po/scripts/tickets.py --project-root . status _bmad-output/initiative-mediastation-mvp` | pass | kod 0; klucze wyniku bez `problems`; `unpinned_after`, `undeclared_after`, `order_conflict` to `[]` |
| „prowizoryczn” poza `## Done when` | `git grep -n -i prowizoryczn` w pliku epiki | pass | dopasowania tylko w `## Notes` (l. 55, 64); `## Done when` (9 punktów) bez dopasowania |
| Punkty `watch` mają odnośnik W albo AD | czytanie `## Done when`; sprawdzenie celów w EXPERIENCE i architekturze | pass | punkty 1–7 cytują W1–W11, J5, AD-1, AD-6, AD-7; w architekturze są akapity „Ruch po pasku”, „OK na kontrolce”, „Schowanie”, „Suwak”, „Pierwszeństwo (W6)”, „Faza `repeat`”; W1–W11 w EXPERIENCE |
| „po wpisie 2/3”, „może zmienić wpis 4” we wpisach 5–9 | `git grep` oraz `tomllib` po polach `description`, `verify`, `references` | pass | dopasowania tylko we wpisach 3 i 4 (dozwolone); wpisy 5–9: brak |
| P1–P5 w wpisach 5–9 | czytanie `tickets.toml` (różnica pól względem `addec06`) | pass | zmienione pola: wpis 5 `description`, `references`; wpisy 6–9 `description`, `verify`, `references`; wpis 6 ma `dotnet` w `verify` |
| P6: `ringRecovered` we wpisie 13 | `tomllib`, szukanie w `description` i `verify` | pass | `ringRecovered` i `pageRingRecovered` obecne, `dotnet` w `verify` |
| P7: DW-364…368 przypisane | `tomllib`, szukanie `DW-36[4-8]` | pass | DW-364, DW-365, DW-368 we wpisie 12; DW-366 we wpisie 8; DW-367 we wpisie 15; brak nowych wpisów |
| Granice: wpisy 1–4, 10, 11, 14 bez zmian; `id` te same; `hitl` | porównanie wpisów `addec06` z HEAD | pass | zmienione tylko wpisy 5–9, 12, 13, 15; zbiór `id` równy; 0 linii `hitl = true` w diffie |
| CRLF | skrypt z Verification | pass | epika 72/72, `tickets.toml` 187/187, plan 116/116 (przed tym dopiskiem); diff 31 i 42 linie, nie cały plik |
| Notes epiki: decyzje 13.4 | czytanie l. 64–72 | pass | 9 linii `Decision (2026-11-28 (auto), Sofia, ticket 13.4, ran on UM760 …)` z powodem: Done when, wpisy 5–9, 13, rejestr, brak podziału |
| Żywa maszyna, Netflix, aplikacja, E2E | nie uruchamiano | not-applicable | wpis bez kodu produktu |

Verification verdict: pass
