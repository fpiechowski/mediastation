---
type: epic
tracker_id: "MED-181"
remote: "nimbalyst://MED-181"
tracker_status: backlog
title: "Aktualizacje przychodzą z publicznego repo, a kod jest prywatny"
parent: initiative-shell-moonlight-settings
covers: [CAP-7]
okrs: [OKR-5]
invariants: [INV-5, INV-6, INV-7, INV-8, INV-9]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: []
refined: true
risk: high
---

# Aktualizacje przychodzą z publicznego repo, a kod jest prywatny

## Description

Przejście na dwa repo w krokach z AD-33: `release.yml` publikuje do obu, aplikacja pyta nowe repo, wydanie pomostowe N i wydanie N+1 dowodzą nowego źródła, a CI mieści się w puli minut prywatnego repo.

## Outcome

Instalacje dostają aktualizacje po zmianie widoczności repo z kodem.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | — (przed podziałem) |

## Invariants

- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-6 — Aktualizacje po zmianie repo:** IF wydania przechodzą do nowego publicznego repo, THEN instalacje z wydaniem pomostowym albo nowszym, a także starsze instalacje zaktualizowane przed zmianą widoczności obecnego repo, shall nadal dostawać aktualizacje. Instalacja starsza niż wydanie pomostowe, która nie zaktualizuje się przed tą zmianą, potrzebuje instalatora.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.
- **INV-9 — Kolejność rozdzielenia repo:** IF Winston nie opisał przejścia albo wydanie z nowego źródła nie działa na zainstalowanych aplikacjach, THEN obecne repo shall zostać publiczne.

## Requirements

- **E05-REQ-01 — Dwa repo:** WHEN tag `v<semver>` uruchomi workflow i repo z kodem ma zmienną `RELEASES_REPO` i sekret `RELEASES_TOKEN`, workflow wydania shall opublikować wydanie w repo z tej zmiennej, a także w repo z kodem, dopóki jest publiczne.
- **E05-REQ-02 — Bez ustawień:** IF nie ma ani zmiennej, ani sekretu, THEN workflow wydania shall publikować jak dziś; IF jest tylko jedno z nich, THEN shall skończyć błędem bez publikacji.
- **E05-REQ-03 — Adres domyślny:** IF domyślnego `update.repo` z kodu nie ma wśród repo, do których ten bieg publikuje, THEN workflow wydania shall skończyć błędem bez publikacji.
- **E05-REQ-04 — Szkic:** MediaStation shall pokazać wydanie użytkownikom dopiero, gdy w każdym repo docelowym ma ono wszystkie pliki; IF publikacja się przerwie przed tym momentem, THEN shall nie pokazać go w żadnym repo.
- **E05-REQ-05 — Zamknięta lista:** MediaStation shall wysyłać do repo z wydaniami tylko instalator (gdy jest), zip, `.sha256`, opis z pliku w repo i `docs/user/**`, bez linków do kodu, a paczka shall nie mieć plików `.pdb`, `.map` ani plików źródłowych.
- **E05-REQ-06 — Dokumentacja:** WHEN wychodzi wydanie stabilne wyższe niż każde widoczne wydanie stabilne w publicznym repo, workflow wydania shall skopiować `docs/user/**` do tego repo; każde inne wydanie shall jej nie zmieniać.
- **E05-REQ-07 — Wyzwalacze CI:** MediaStation shall uruchamiać `ci.yml` tylko dla pushu na `master` i `release/**` oraz dla pull requesta, i pomijać zmiany, których nie czyta żaden test.
- **E05-REQ-08 — Bez drugiej bramki:** WHEN ten sam commit ma zielony bieg `ci.yml` z pełną bramką, workflow wydania shall nie powtarzać bramki; IF takiego biegu nie ma albo nie da się go sprawdzić, THEN shall uruchomić bramkę.
- **E05-REQ-09 — Czas na 2 rdzeniach:** MediaStation shall mieć limit czasu joba i kroków bramki z zapisanego obliczenia dla 2 rdzeni z zapasem, oznaczonego jako szacunek.
- **E05-REQ-10 — Zapas bez minut:** MediaStation shall pozwalać zbudować paczkę lokalnie i opublikować ją tym samym skryptem, którego używa workflow.
- **E05-REQ-11 (OKR-5) — Nowy adres:** WHEN `settings.json` nie ma `update.repo` albo ma starą wartość `fpiechowski/mediastation`, MediaStation shall pytać repo z wydaniami, a przy starej jawnej wartości zapisać `info updateRepoMigrated`.
- **E05-REQ-12 — Inny adres:** IF `update.repo` ma inną jawną wartość, THEN MediaStation shall używać jej bez zmian.
- **E05-REQ-13 — Bez tokena i szkicu:** MediaStation shall pytać o wydania bez tokena i nie proponować wydania ze szkicu.

## Story Coverage Matrix

| Story | Chunky Vertical Slice | Requirements Covered | Binding Invariants | OKRs Moved |
| --- | --- | --- | --- | --- |
| **S1** (bilet 5.1) | Publikacja do dwóch repo | E05-REQ-01 do E05-REQ-06 | INV-6, INV-8, INV-9 | OKR-5 |
| **S2** (bilet 5.2) | CI dla prywatnego repo | E05-REQ-07 do E05-REQ-10 | INV-8 | OKR-5 |
| **S4** (bilet 5.4) | Token tylko w czystym jobie publikacji i dokumentacja z najwyższego wydania | E05-REQ-06 | INV-6, INV-8, INV-9 | OKR-5 |
| **S3** (bilet 5.3) | Nowy adres w aplikacji (wydanie pomostowe) | E05-REQ-11 do E05-REQ-13 | INV-5, INV-6, INV-7, INV-8, INV-9 | OKR-5 |

## Czekanie na użytkownika

Żadna sesja nie robi tych kroków. Numery kroków są z AD-33.

| Kiedy | Krok | Co robi użytkownik |
| --- | --- | --- |
| przed biletem 5.3 | 3 | Dopiero po scaleniu biletu o dwóch jobach w `release.yml` i po wypchnięciu `master` na GitHub (DW-629). Tworzy token „fine-grained” tylko do tego repo z prawem „Contents: Read and write”. W repo z kodem wpisuje go jako sekret `RELEASES_TOKEN`, a `fpiechowski/mediastation-releases` jako zmienną `RELEASES_REPO`. |
| po biletach 5.1, 5.3 i 5.4 | 5 | Wypycha `master` na GitHub i daje tag wersji N. Sprawdza, że wydanie z plikami jest w obu repo. |
| potem | 6 | Aktualizuje MediaStation na UM760 do N i sprawdza w logu, że sprawdzenie wersji ma nowy adres. |
| potem | 7 | Daje tag N+1 i aktualizuje z aplikacji. Kafelki i logowanie do Netflixa zostają bez zmian. |
| po bilecie 5.2 | 8 | Wypycha `master` i sprawdza, że jeden bieg `ci.yml` jest zielony. Czerwony bieg zgłasza. |
| przed krokiem 9 | decyzja | Wybiera, co dzieje się ponad pulę minut. Domyślnie plan Free bez płatności (0 USD): biegi czekają do następnego miesiąca. |
| po krokach 7 i 8 | 9 | Sprawdza, że każda znana instalacja ma co najmniej N, i zmienia repo z kodem na prywatne. Strona repo bez logowania daje wtedy błąd 404. |
| po kroku 9 | 10 | Daje tag wersji testowej z prywatnego repo, aktualizuje instalację testową i sprawdza zużycie minut. Z pierwszego biegu `ci.yml` w prywatnym repo bierze czas bramki; gdy limit czasu nie pasuje, zgłasza to do poprawki (E05-REQ-09). |

Do końca kroku 7 repo z kodem zostaje publiczne (INV-9).

## Done when

1. Aplikacja w domu autora zaktualizowała się do N+1 z nowego publicznego repo, a kafelki i logowanie zostały bez zmian (OKR-5, INV-5, INV-6).
2. Publiczne repo ma wydania, zgłoszenia i README, bez kodu i historii.
3. Dopiero potem użytkownik zmienił repo z kodem na prywatne (INV-9), a prerelease z prywatnego repo dotarł do instalacji testowej.
4. `ci.yml` w regułach dla prywatnego repo ma zielony bieg, a limity czasu wynikają z zapisanego obliczenia (szacunek). Otwarte do kroku 10: czas bramki z pierwszego biegu CI w prywatnym repo i poprawka limitu, gdy trzeba.
5. Najwyższe wydanie stabilne kopiuje `docs/user/**` do publicznego repo, a test paczki pilnuje zamkniętej listy publikowanych plików (AD-33).

## Boundaries

- Non-goal: tworzenie tokenu, tagów i zmiana widoczności przez sesję agenta; robi to użytkownik.
- Non-goal: open source, podpis kodu, winget i Microsoft Store.
- Touch point: treść dokumentacji dla użytkownika; owner: epic-dokumentacja-uzytkownika.
- Touch point: plik instalatora w wydaniu; owner: epic-instalator.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-17, AD-20)

## Notes

- Jawne czekanie na użytkownika: sekcja „Czekanie na użytkownika”. Bilety zespołu mają `hitl = false`. Bilet 5.3 ma `unknown` i nie startuje, dopóki użytkownik nie zrobi kroku 3. Krok 3 czeka na scalenie biletu 5.4 i push `master` (DW-629).
- Bilety 5.1 i 5.2 (kroki 1 i 8 z AD-33) nie czekają na użytkownika. Epika nie ma `after`, więc mogą ruszyć od razu.
- Fakt (2026-12-27, ran on ALDER): krok 2 z AD-33 jest zrobiony (Program Lead za zgodą użytkownika; od Initiative Leada). Publiczne repo wydań to `fpiechowski/mediastation-releases`, gałąź `main`, commit `682853f2` z README po angielsku. API, strona i README odpowiadają 200 bez logowania. Ta nazwa to domyślne `update.repo` i wartość `RELEASES_REPO`. Nie ma jeszcze tokenu, sekretu `RELEASES_TOKEN`, zmiennej `RELEASES_REPO` ani tagu `v*`.
- Open question: CI ponad pulę minut: płatność z limitem albo plan Pro? Właściciel: autor. Termin: przed krokiem 9.
- Przed krokiem 9 trzeba zmienić `update_source` modułów `fp-*`, który wskazuje repo z kodem (handoff Winstona, `process:`). Właściciel: Process Lead. Zrobione (2026-12-25 (auto), Sofia): commit `fee12c2d`, źródło to `file:.agents/skills`.
- Decision (2026-12-26 (auto), Sofia): do decyzji użytkownika CI kosztuje 0 USD (plan Free bez metody płatności), według AD-33.
- Decision (2026-12-26 (auto), Sofia): nazwa publicznego repo stoi w dwóch zgodnych miejscach: zmienna `RELEASES_REPO` i domyślne `update.repo` w kodzie. E05-REQ-03 pilnuje ich zgodności.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): 3 bilety. 5.1 idzie pierwszy, bo publikacja do dwóch repo to najbardziej ryzykowna droga i nie da się jej uruchomić w teście. 5.2 idzie po 5.1, bo oba zmieniają `release.yml` i `ReleaseWorkflowTests`.
- Decision (2026-12-26 (auto), Sofia): scalony bilet 5.3 blokuje każde wydanie, dopóki nie ma zmiennej i sekretu (E05-REQ-03). Dlatego czeka na kroki 2 i 3.
- Decision (2026-12-26 (auto), Sofia): epika bez osobnego `prd-epic`, `ux-epic` i `arch-epic`. Zachowanie opisuje AD-33, a epika nie ma ekranów.
- Kolizje plików (odczyt drzewa i kodu 2026-12-26, ran on ALDER):
  - Bilet 5.1: `.github/workflows/release.yml`, `tools/package.ps1`, `tools/check-release-package.ps1`, nowy skrypt publikacji, `ReleaseWorkflowTests`, `docs/release.md`, nowy `docs/release-notes.md`. Nie ma wspólnych plików z biletem 4.1 ani z kodem aktualizacji. Z epic-instalator: `release.yml` i `package.ps1` (repo idzie przed instalatorem).
  - Bilet 5.2: `ci.yml`, `release.yml`, `CiWorkflowTests`, `ReleaseWorkflowTests`, `docs/release.md`, `tools/run-gates.ps1` i `RunGatesScriptTests` (limity kroków). Bilet epiki 2, 3 albo 4, który zmienia kroki albo limity bramki, koliduje z nim. Nie ma wspólnych plików z biletem 4.1 ani z kodem aktualizacji.
  - Bilet 5.3: `Settings.cs` (`UpdateSettings`), `UpdaterSetup.cs`, możliwe `CompositionRoot.cs`, `tools/samples/config/settings.json`, `ConfigValidationTests`, `UpdateLogicTests`, `UpdaterTests`, `docs/release.md`. `docs/release.md` zmienia też 5.2: drugie scalenie bierze najpierw `master`. Z biletem 4.1: tylko `CompositionRoot.cs`, gdy 5.3 go zmieni. Bilet 4.3 (zmiana kanału aktualizacji) zmienia `Updater.cs`, `CompositionRoot.cs` i te same testy Updatera.
  - Bilet 5.4 (2026-12-27 (auto), Sofia): `release.yml`, `tools/publish-release.ps1`, `ReleaseWorkflowTests`, testy skryptu publikacji, `docs/release.md`. Bilet 6.5 zmienia też `release.yml`; najlepiej budować go po 5.4.
  - Ocena: 5.1 i 5.2 można budować obok każdej epiki 2, 3 i 4. 5.3 można budować obok 4.1; z 4.3 nie scalaj jednocześnie, a drugi z nich bierze `master` i bramkę od nowa.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): 4 bilety. Nowy bilet 5.4 (AD-33, „Dwa joby”; DW-626, DW-629) stoi po 5.2, bo oba zmieniają `release.yml` i `ReleaseWorkflowTests`. Bilet 5.3 czeka na niego, bo token wolno wpisać dopiero po 5.4.
- DW-417 (dwie bramki na jeden commit w pull requeście) należy do biletu 5.2.
- Decision (2026-12-28 (auto), Initiative Lead; zapis: Sofia, ran on ALDER): bilet 5.2 nie mierzy bramki na 2 rdzeniach. Powód: reguła użytkownika z 2026-12-28 (`83e6fce9`, `fp-lead-core`, `references/ticket-builds.md`): „Run no other full gate, also not to measure its time”. Limit `timeout-minutes` wynika z obliczenia (czasy kroków z ostatnich logów bramki scalenia na ALDER i z biegów CI, przeliczone na 2 rdzenie, z zapasem) i jest szacunkiem. Pomiar daje pierwszy bieg CI w prywatnym repo; wtedy limit się poprawia, gdy trzeba. Ten bieg to otwarta pozycja akceptacji, nie spełniona.
- Bez dowodu z żywego biegu: `live_run` jest `false`. Prawdziwe wydania, aktualizację i prywatne repo sprawdza użytkownik w akceptacji epiki.
- Decision (2026-12-26 (auto), Epic Lead, ran on ALDER): bilet 5.1 nie dodaje nowego kroku do `tools/run-gates.ps1`. Jego testy wchodzą do istniejących kroków (testy .NET, self-test `tools/check-release-package.ps1`). Nowy krok albo czysty check to osobna decyzja Epic Leada (czas bramki, AD-20).
- Czas bramki (2026-12-27 (auto), Epic Lead, ran on ALDER, `__COMPAT_LAYER` pusty, `DOTNET-SDK version=10.0.402`): bramka scalenia 5.1 (drzewo jak `master` po merge `592c406e`) trwała 2612 s sumy kroków (selftests 1251 s), przy obciążonej maszynie (równoległe testy innych sesji). Nie zmierzono biegu odniesienia przed pierwszym merge: porównanie z 2100 s z `AGENTS.md` pochodzi z innego środowiska. Wzrost zostaje; po ostatnim merge epiki zmierzyć bramkę jeszcze raz i porównać.
