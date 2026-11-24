---
title: 'Diagnoza DW-301: seria SendInput do Notatnika gubi kolejność znaków także na master'
type: 'bugfix'
ticket: '8'
created: '2026-11-24'
status: 'done'
baseline_revision: '7923629c23b360a9a31e76dee0440f0f2c3c15fb'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred: ['DW-311']
---

<intent-contract>

## Intent

**Problem:** `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order` (pięć wywołań bez czekania: `a`, `ł`, „Usuń”, `c`, `ź` → `acź`) pada niestale na UM760 także na `master` (8.25: grupa klasy 3 z 3 przebiegów z porażką, pełne `dotnet test` 2 z 3), a w tej epice przechodzi w każdym pełnym przebiegu. Nie wiadomo, czy to wada testu, kolejki `foreground-text` (odstęp 10 ms, DW-247; dwa wątki `SendInput`, DW-251) czy samego `SendInput`; wada kolejności byłaby wadą produktu przed OSK nad Plexem (story 9 = 10.9).

**Approach:** Spike: celowo odtworzyć porażkę powtórzeniami i zmianą warunków (obciążenie, kolejność grupy, stan okna i foreground, odstęp, hook, drugi wątek `SendInput`), zmierzyć odsetek złej kolejności i zapisać przyczynę, pomiar i decyzję (poprawka testu tu albo poprawka produktu w 10.9) w Notes epiki i w DW-301. Kod produktu się nie zmienia; zmienia się tylko test (diagnostyka, opcjonalny pomiar, poprawka, jeśli wada jest w teście).

## Boundaries & Constraints

**Always:** Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series, sprawdzone komendą z AGENTS.md 2026-11-24); Notatnik `Microsoft.WindowsNotepad` 11.2609.11.0 (sprawdzić ponownie przy pomiarze i zapisać). Test pisze tylko do własnego pliku i własnej karty; reguły `NotepadWindow` (klucz tylko po `AssertOwnDocumentIsActive`, zamknięcie tylko własnej karty i okna, bez `taskkill`) zostają. Każdy wynik testu-przedmiotu to dowód, nie wykluczenie; każdy inny padający test w `dotnet test` blokuje (nazwa i 3 powtórzenia). Zapisy w Notes i DW po polsku, z datą i `(auto)`, „ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)”. Nowe DW tylko od DW-310 (sprawdzić rejestr przed wzięciem numeru).

**Never:** Zmiana `src/` (w tym `ForegroundTextSink.DefaultMinGap`, `KeyInjector`, port `IForegroundTextSink`); `showId` w pozycjach kolejki (DW-249) to decyzja Winstona: jeśli pomiar pokaże, że bez niego DW-250 się nie domknie, tylko zapis i flaga dla 10.9. Żadnych `hitl = true`. Żadnej zmiany `merge_checks` ani `tools/`. Wyłączanie, `Skip` albo luzowanie asercji testu-przedmiotu (`acź` w kolejności) jako „poprawka”. Klawisz do karty lub okna Notatnika osoby. Zmiana statusu wpisu 8 w `tickets.toml` (robi to Ticket lead).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Odtworzone, tylko w warunku testu | porażki tylko przy świeżym oknie, bez rozgrzewki, bez hooka albo przez kolejność grupy | wada testu: poprawka testu przy domyślnym `minGap` 10 ms; po niej test 20/20 z rzędu i grupa klasy bez porażki w warunku, który odtwarzał | asercja `acź` bez zmian |
| Odtworzone w warunku produktu | porażki przy rozgrzanym oknie na pierwszym planie, z hookiem LL, odstęp 10 ms | wada produktu: test bez poprawki, zalecana poprawka dla 10.9 (odstęp z marginesem z pomiaru odstępów albo scalanie sąsiednich `TypeText` w jedno `SendInput`) | DW-301 zostaje `open`, właściciel 10.9 |
| Odtworzone mimo dużego odstępu | porażki także przy 40 ms w rozgrzanym oknie | przyczyna w `SendInput`/Notatniku: zapis i zalecenie dla 10.9 | jak wyżej |
| Brak odtworzenia | żadna komórka macierzy nie daje porażki | ważny wynik: liczba przebiegów i warunki w Notes i DW-301; test zostaje z lepszą diagnostyką | DW-301 `open` z warunkiem ponownego otwarcia spike'a: następna porażka z treścią w komunikacie |
| Porażka bez treści | `Open` nie znajduje okna, foreground utracony (`textInsertDropped`) | osobna klasa porażki w zapisie, nie liczona jako zła kolejność | zapisać komunikat i liczbę |

</intent-contract>

## Code Map

- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:140-167` -- test-przedmiot; porażka ok. 20 s = timeout `WaitFor` w :161, komunikat podaje tylko długość tekstu, nie treść. Strzela zaraz po `NotepadWindow.Open` (:486-534: `ForegroundHelper.Take`, `Sleep(500)`, bez rozgrzewki), bez hooka LL (produkt ma zawsze hook `InputHub`, DW-247 Update). Rig do ponownego użycia: `NotepadWindow`, `NewSink` (:271, konstruktor sinka przyjmuje `minGap`), `KeyHookProbe`, `Step`, `RestoreBaseline`, `Appended`, `WaitFor`.
- `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs:163-225` -- tylko do odczytu: odstęp liczony od poprzedniej wysyłki przed porównaniem `GA_ROOT`; jeden wątek, kolejność FIFO.
- `src/MediaStation.App/Platform/Input/KeyInjector.cs:22-77` -- tylko do odczytu: `TrySendKey` (`VK_BACK`, `wScan` 0) i `TrySendUnicode` (jedno `SendInput` na wywołanie).
- `tests/MediaStation.App.Tests/*.cs` z `[Collection("ForegroundHarness")]` -- 8 klas biegnie po kolei w tej kolekcji; reszta App.Tests i cały Core.Tests biegną równolegle (obciążenie). Żaden inny test nie woła prawdziwego `SendInput` (sprawdzone grep), więc DW-251 w teście nie występuje bez sztucznego drugiego wątku.
- `_bmad/custom/fp-orchestrator.toml:8` -- `merge_checks` to gołe `dotnet test`; kategorii `LiveDesktop` nie ma w kodzie (grep), więc test jest w kontroli scalenia, wbrew opisowi wpisu.
- `global.json` -- MTP (xunit.v3 4.0.2): filtr działa jako `--filter "FullyQualifiedName~..."` albo `--filter-method`/`--filter-class`; sprawdzić, że wybrany filtr uruchamia dokładnie oczekiwaną liczbę testów.
- `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` (Notes) i `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-301 :3127, DW-247 :2553, DW-251 :2600) -- miejsca zapisu wyniku; wzór wpisu: „Decision (2026-11-24 (auto), Plan 10.4, ran on UM760 …)” w Notes.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- (1) komunikat porażki testu-przedmiotu podaje treść własnego dokumentu (tylko tekst testu), wpisy logu sinka i czas od foreground do pierwszego wywołania; (2) dodać pomiar opt-in (pomijany `Assert.Skip`, gdy nie ma zmiennej `MEDIASTATION_DW301_RUNS`), który na tym samym rigu robi N przebiegów serii i dopisuje jedną linię JSON na przebieg (warunki, `ok`, treść własnego dokumentu, czasy, wpisy logu) do pliku z `MEDIASTATION_DW301_OUT`; warunki ze zmiennych: odstęp sinka (domyślnie 10 ms), hook LL tak/nie, rozgrzewka (jeden klawisz `Step` wpisany i skasowany przed serią) tak/nie, odczekanie po `Open` (domyślnie 500 ms), drugi wątek z `KeyInjector.TrySendKey(VK_SHIFT)` w trakcie serii (model DW-251) tak/nie -- powtarzalny pomiar, który 10.9 może użyć do sprawdzenia poprawki; nic nie zmienia zwykłego przebiegu poza jednym pominiętym testem.
- [x] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/tickets/spike-diagnoza-dw-301-seria-sendinput-do-notatnika-gubi-kolejnosc-plan.md` (Implementation Notes; pliki JSONL pomiaru poza repo, w `%TEMP%`) -- macierz na UM760, liczby przebiegów co najmniej: M0 pełne `dotnet test` ×5; M1 grupa klasy `ForegroundTextSinkNotepadTests` ×10 bez obciążenia i ×10 z obciążeniem (warunek 8.25), z zapisaną kolejnością testów; M2 sam test ×30 bez obciążenia i ×30 z obciążeniem; M3 pomiar domyślny ×50 bez i ×50 z obciążeniem; M4 +hook ×50 z obciążeniem; M5 +hook +rozgrzewka ×50 z obciążeniem; M6 odstępy 0, 2, 20, 40 ms ×30 każdy (z hookiem, z obciążeniem; z rozgrzewką i bez, jeśli M4 i M5 się różnią); M7 drugi wątek ×30; M8 odczekanie 3000 ms ×30. Obciążenie = `dotnet test tests/MediaStation.Core.Tests --no-build` w pętli równolegle. Gdy żadna komórka nie odtwarza: jeszcze M1 ×20 z obciążeniem, potem wynik „brak odtworzenia”. Każda porażka: klasa (zła kolejność / foreground utracony / brak okna) i treść.
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- tylko przy werdykcie „wada testu”: poprawka rigu testu-przedmiotu tak, by usunąć warunek, którego produkt nie ma (wskazany pomiarem), bez zmiany asercji `acź` i bez zmiany `minGap` produktu -- wiersz 1 macierzy I/O.
- [x] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` -- wpis Notes „Decision (2026-11-24 (auto), Dev 10.8, ran on UM760 …)”: przyczyna, pomiar (liczby z macierzy, odsetek złej kolejności, odstęp, wersja Notatnika), decyzja (poprawka testu / produktu w 10.9 / brak odtworzenia), zalecana poprawka dla 10.9 z odstępem z M6, czy DW-251 wpływa (M7), flaga DW-249 dla Winstona tylko, gdy pomiar jej wymaga; fakt o `LiveDesktop` i `merge_checks`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update DW-301 z tym samym wynikiem i statusem (`done` tylko przy poprawce testu i 20/20; inaczej `open`, właściciel 10.9 albo warunek ponownego otwarcia); krótkie Update DW-247 (margines odstępu z M6) i DW-251 (wynik M7); nowe DW od DW-310 tylko dla ustalenia bez wpisu.

**Acceptance Criteria:**
- Given gałąź na UM760, when Dev skończy pomiar, then Implementation Notes mają tabelę macierzy M0-M8 z liczbą przebiegów i porażek na komórkę, klasą i treścią każdej porażki, wersją Notatnika i kolejnością testów grupy M1.
- Given zapis w Notes epiki i w DW-301, when czyta je 10.9, then wskazują jedną decyzję zgodną z macierzą I/O i (dla wady produktu) konkretny odstęp albo scalanie z liczbami z M6.
- Given zwykłe `dotnet test` (bez `MEDIASTATION_DW301_RUNS`), when biegnie, then pomiar jest pominięty, każdy inny test przechodzi, a `git diff 7923629 -- src/` jest pusty.
- Given werdykt „wada testu”, when test-przedmiot biegnie 20 razy z rzędu sam i 3 razy w grupie klasy w warunku, który odtwarzał porażkę, then 20/20 i 3/3 bez porażki.

## Implementation Notes

Dev 10.8 (2026-11-24 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), Windows 11 10.0.26300, Notatnik `Microsoft.WindowsNotepad` 11.2609.11.0 (odczytane z ścieżki procesu okna testu w każdym przebiegu pomiaru). Sterownik `run-matrix.sh`, linie JSON serii i `summary-matrix.tsv` są w `spike-diagnoza-dw-301-pomiar/` (README tam); logi pełnych przebiegów `dotnet test` (M0, M1, M2 i kolumna „przed”) zostały w `%TEMP%\dw301\` i nie są w repozytorium, więc liczby „przed” (29/31, 9/10, 10/10) nie mają tu archiwum.

### Co zmieniono (tylko test)

- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs`:
  - komunikat porażki testu-przedmiotu podaje treść własnego dokumentu, wpisy logu sinka, czas od foreground do pierwszego wywołania i wersję Notatnika (`FailureContext`);
  - `NotepadWindow.Open(settle)` (domyślnie 500 ms jak dotąd), `SinceForeground`, `Version`; `Open` przy nieudanym przejęciu foreground opisuje, kto trzyma foreground (`ForegroundHelper.Diagnose`);
  - pomiar opt-in `Dw301_burst_measurement_opt_in` (pomijany bez `MEDIASTATION_DW301_RUNS`; zmienne `MEDIASTATION_DW301_OUT/CELL/GAP_MS/HOOK/WARMUP/SETTLE_MS/SECOND_THREAD`), jedna linia JSON na przebieg;
  - **poprawka testu** w `ForegroundHelper.Take`: przed każdą z prób 2-4 (najwyżej 3 stuknięcia) i tylko gdy foreground nie należy do procesu Notepad (Notatnik osoby), przed `SetForegroundWindow` idzie stuknięcie Alt (`TapAlt`, `SendInput` ze znacznikiem aplikacji). Alt trafia do okna, które trzyma foreground (tu Nimbalyst), a nie do dokumentu Notatnika. Asercja `acź`, `minGap` i `src/` bez zmian.
- `git diff 7923629 -- src/ tools/ _bmad/custom/` jest pusty.

### Co pokazał pomiar (skrót)

Porażka testu na UM760 **nie jest złą kolejnością znaków**. W 500 seriach pomiaru (M3-M8) i w 85 przebiegach samego testu-przedmiotu po poprawce (M0-M2) kolejność `acź` nigdy nie była zła; przy odstępie 0 ms, z hookiem LL, z obciążeniem, ze stuknięciami `VK_SHIFT` z drugiego wątku (DW-251) i po 3 s od foreground też nie. Porażka (ok. 20 s) to `Assert.True(ForegroundHelper.Take(...))` w `NotepadWindow.Open`: „Notepad could not be put in the foreground”, gdy foreground trzyma okno `Chrome_WidgetWin_1` procesu Nimbalyst (wspólny host agenta na tej maszynie). Trafia pierwszy test, który w procesie testowym prosi o foreground (potem foreground idzie); pierwszy w klasie jest `A_surrogate_pair_...`, test-przedmiot jest trzeci i dlatego w grupie nie padał, a jako jedyny test uruchomiony sam (`--filter`) jest pierwszy i pada za każdym razem. Klasyczne odblokowanie blokady foreground (stuknięcie Alt przed `SetForegroundWindow`) usuwa porażkę (patrz tabela: przed poprawką 29 z 31 przebiegów samego testu pada, po niej 0 z 60).

### Macierz pomiaru

Kolumna „przed” to kod testu sprzed poprawki (`Take` bez Alt, ten sam rig, `minGap` 10 ms), kolumna „po” to HEAD z poprawką. Rewizja kodu (Review 10.8): M3b-M8 biegły na pierwszej wersji poprawki (stuknięcie Alt przed każdą próbą od drugiej, bez limitu) i z wcześniejszym klasyfikatorem; M3a, M2a i M1a „po” na wersji z limitem 3. Seria sama (`Burst`, sink, `minGap`) jest w obu wersjach ta sama, a linie JSON mają surowe wpisy logu sinka: we wszystkich 500 jest 5 wpisów (498× pięć `foregroundTextSent`, 2× pięć `foregroundMismatch`) i `ownActive: true`, więc klasyfikator po przeglądzie dałby te same klasy. Obciążenie = `dotnet test tests/MediaStation.Core.Tests --no-build` w pętli równolegle. „Zła kolejność” = treść dokumentu różna od `acź` przy 5 wpisach `foregroundTextSent` w logu sinka.

| Komórka | Warunek | Przebiegi | Porażki | Klasa i treść porażek |
|---|---|---|---|---|
| M0 | pełne `dotnet test` (4144 testy, 1 pominięty) po poprawce | 5 | 0 | test-przedmiot przeszedł 5/5 |
| M1a przed | grupa klasy `ForegroundTextSinkNotepadTests`, bez obciążenia | 10 | 9 | 9× `A_surrogate_pair_...` (pierwszy test): „Notepad could not be put in the foreground”, 20 s; w 1 przebiegu także `Polish_letters_...`: „the control did not reach 11 characters, it holds 10” (zgubiony znak, patrz niżej); test-przedmiot 10/10 zielony |
| M1b przed | grupa, z obciążeniem | 10 | 10 | 10× `A_surrogate_pair_...` jak wyżej; test-przedmiot 10/10 zielony |
| M1a po | grupa, bez obciążenia | 10 | 1 | `The_foreground_gate_accepts_...`: „the top-level window of Notepad is not the foreground” (foreground odebrany po przejęciu, klasa „foreground utracony”); test-przedmiot 10/10 zielony |
| M1b po | grupa, z obciążeniem | 10 | 0 | test-przedmiot 10/10 |
| M2a przed | sam test-przedmiot, bez obciążenia | 31 | 29 | 29× „Notepad could not be put in the foreground; foreground is class 'Chrome_WidgetWin_1' of process 'Nimbalyst'…”; 2 zielone to pierwszy przebieg każdego uruchomienia sterownika |
| M2a po | sam test-przedmiot, bez obciążenia | 30 | 0 | – |
| M2b po | sam test-przedmiot, z obciążeniem | 30 | 0 | – |
| (wariant) | ten sam test przed poprawką z `SwitchToThisWindow` | 5 | 4 | jak M2a przed (1 zielony: pierwszy) |
| (wariant) | ten sam test z Alt od pierwszej próby | 17 | 0 | – |
| M3a po | pomiar domyślny (odstęp 10 ms, bez hooka, bez rozgrzewki, 500 ms), bez obciążenia | 50 | 0 | `ok` 50, `arrived` mediana 77,5 ms (maks. 83) |
| M3b po | jak M3a, z obciążeniem | 50 | 0 | `ok` 50, `arrived` maks. 80 ms |
| M4 po | + hook LL, z obciążeniem | 50 | 0 | `ok` 50, maks. 82 ms |
| M5 po | + hook + rozgrzewka (`w` wpisane i skasowane), z obciążeniem | 50 | 0 | `ok` 50, maks. 85 ms |
| M6 odstęp 0 ms, zimne | hook, z obciążeniem | 30 | 2 | 2× „foreground utracony” (5 wpisów `textInsertDropped foregroundMismatch`, treść pusta), 0× zła kolejność; 28 `ok`, seria wychodzi w 16 ms, dociera w 31 ms (mediana) |
| M6 odstęp 0 ms, rozgrzane | j.w. + rozgrzewka | 30 | 0 | `ok` 30 |
| M6 odstęp 2 ms, zimne / rozgrzane | j.w. | 30 + 30 | 0 | `ok` 60, `arrived` maks. 79 / 88 ms (zegar timera 15,6 ms: 2 ms i 10 ms dają ten sam rytm) |
| M6 odstęp 20 ms, zimne / rozgrzane | j.w. | 30 + 30 | 0 | `ok` 60, maks. 144 / 151 ms |
| M6 odstęp 40 ms, zimne / rozgrzane | j.w. | 30 + 30 | 0 | `ok` 60, maks. 207 / 217 ms |
| M7 po | hook + drugi wątek `TrySendKey(VK_SHIFT)` co 3 ms w trakcie serii (181 stuknięć), z obciążeniem | 30 | 0 | `ok` 30, maks. 94 ms |
| M8 po | hook, odczekanie 3000 ms po foreground, z obciążeniem | 30 | 0 | `ok` 30, maks. 86 ms |

Kolejność testów grupy M1 była stała we wszystkich 40 przebiegach: `A_surrogate_pair_...`, `The_foreground_gate_...`, `A_burst_of_keys_...` (test-przedmiot), `A_foreign_window_...`, `Polish_letters_...` (plus pominięty `Dw301_burst_measurement_opt_in`).

Zgubiony znak w M1a przed (`Polish_letters_...`, `Step`: „holds 10” zamiast 11): ta sama klasa co „foreground utracony” (sink zapisuje `textInsertDropped` i pomija znak, gdy foreground przejmie okno Nimbalyst między wywołaniami); nie zdarzyła się zła kolejność. Sam przypadek `Step` nie ma w logu wpisu, więc to przypisanie jest wnioskiem, nie pomiarem.

### Wnioski dla decyzji

- Wada testu (wiersz 1 macierzy I/O, przyczyna inna niż założone hipotezy a-d): przejęcie foreground przez `ForegroundHelper.Take` bez odblokowania blokady foreground, gdy foreground trzyma okno Electrona. Poprawka: stuknięcie Alt od drugiej próby. Po niej (wersja z nieograniczoną liczbą stuknięć, M0-M8): test-przedmiot sam 30/30 bez obciążenia i 30/30 z obciążeniem, w grupie klasy 20/20 (w 1 przebiegu padł inny test, DW-310), w pełnym `dotnet test` 5/5. Po poprawkach przeglądu (limit 3 stuknięć, pominięcie Notatnika osoby) powtórka: test sam 30/30, grupa klasy 10/10, 50 serii pomiaru `ok` i pełne `dotnet test` 4143 zielone z 1 pominiętym (pomiar opt-in). E2E powtórzy 20 i 3 na końcowym HEAD.
- Produkt: zła kolejność `SendInput` nie wystąpiła ani razu w 500 seriach (odstęp 0-40 ms, hook, rozgrzewka, drugi wątek, odczekanie 3 s). Odstęp 10 ms z DW-247 zostaje (bez zmiany `src/`); ten Notatnik (11.2609.11.0) nie odtwarza już gubienia przy 0 ms. DW-251: drugi wątek `SendInput` nie wpłynął na kolejność w M7. `showId` w kolejce (DW-249): pomiar tego nie wymagał, flaga dla Winstona zbędna.
- Resztka: „foreground utracony po przejęciu” (M1a po 1 z 10, M6 odstęp 0 ms 2 z 30, przed poprawką raz zgubiony znak w `Polish_letters`) to osobna klasa środowiskowa (okno hosta agenta odbiera foreground); zapis jako DW-310.

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 34 findings — high 0, medium 11, low 23, false 0, maybe-false 0
- findings:
  - `[medium]` `[patch]` (BH) DW-301 Update says `done` while the `status:` line says `open` — real: contradicted text; patched: status stays `open` until the green E2E, the Update says so and the epic Note matches
  - `[medium]` `[patch]` (BH) `done` set before 20/20 and 3/3 group proof exists — real: the plan allows `done` only with the proof; patched together with the previous row
  - `[low]` `[patch]` (BH) plan says 20/20 in the group while M1a po had 1 failure — real: 20/20 was the subject test; patched wording in Wnioski, Notes and DW-301 (subject 20/20, 1 run failed another test)
  - `[medium]` `[patch]` (BH) merge gate stays flaky, DW-310 is `low` and owned by another epic — real: severity raised to medium, rule for the Build lead (retry on a foreground message) written in DW-310 and the epic Note; the `LiveDesktop` fact stays in the Note
  - `[medium]` `[patch]` (BH) Alt tap goes into whatever window holds the foreground — real: patched: at most 3 taps, never when the foreground is a Notepad process, the comment names the target; residual: the tap still reaches a non-Notepad foreground (Nimbalyst), accepted and documented
  - `[low]` `[reject]` (BH) cause partly inferred; why Alt starts at attempt 2; no regression test — the inference is stated as such in the Notes (8.25) and the effect is measured (29/31 to 0/60, Alt variant 17/17); a unit test of `Take` would need a live desktop and E2E repeats it; the Alt-from-attempt-1 choice only avoids a key where it is not needed
  - `[medium]` `[patch]` (BH) `Diagnose` runs on every successful `Open` — real: the message was built eagerly; patched with `taken ? "" : ...`
  - `[low]` `[patch]` (BH) `Diagnose` records the title of a person's window — real: title dropped, class and process remain
  - `[low]` `[patch]` (BH) `FailureContext` reads `Text()` twice and can throw in the failure path — real: one snapshot and a catch; messages built only on failure
  - `[low]` `[patch]` (BH) measurement: `int.Parse`, runs 0, `foregroundTakeFailed` also matches `is not the foreground`, `Data!` lookups — real: TryParse with a check, OUT required, the class matches `could not be put in the foreground` only, lookups through `TryGetValue`
  - `[low]` `[patch]` (BH) M7 conclusion stronger than a Shift-tap model supports — real: DW-251 Update now names the model's limits (no `KeyInjectionPump`, no Unicode packets or `VK_BACK` on the second thread, one Notepad version)
  - `[medium]` `[patch]` (BH) plan left stale (Auto Run Result, Tasks, Design Notes, empty logs, data only in %TEMP%) — real: Tasks ticked, Design Notes outcome written, Auto Run Result and this log filled, driver and data copied to `spike-diagnoza-dw-301-pomiar/` (M3a lost, README says so); `ticket: '8'` is the id format of the tree (false)
  - `[low]` `[patch]` (BH) epic Note is one 3000-character paragraph — real: split into the diagnosis and the hand-off for 10.9
  - `[medium]` `[patch]` (EC) `Diagnose` evaluated on every `Open`; exception on a gone process — duplicate of the BH row on `Diagnose`; also patched: catch of `InvalidOperationException` and `Win32Exception`, pid 0 gives `none`
  - `[low]` `[patch]` (EC) `Diagnose` null foreground or exit race — patched together with the previous row
  - `[medium]` `[patch]` (EC) `TapAlt` on every attempt after the first, up to ~200 taps in 20 s — real: patched to attempts 1-3 only
  - `[low]` `[reject]` (EC) `TapAlt` ignores the `SendInput` result and a lone Alt-up may reach Notepad — a lone Alt-up needs the foreground to change inside one `SendInput` call; never observed in 60 runs; the fix would add a sleep and a log in a test rig
  - `[low]` `[patch]` (EC) orphaned second thread when the burst throws — real: `try/finally` stops and joins it
  - `[low]` `[patch]` (EC) `entry.Data!` lookups throw and turn a finished run into `error` — real: `TryGetValue`
  - `[low]` `[patch]` (EC) clean-up error overwrites a recorded result — real: `cleanupError` field, the result is kept
  - `[low]` `[patch]` (EC) `MEDIASTATION_DW301_RUNS`/`OUT` unvalidated, negative gap or settle — real: validated, negatives clamped to 0
  - `[medium]` `[patch]` (EC) `wrongOrder` assigned to slow arrival or a missing log entry — real: `sinkIncomplete` and `sendFailed` classes added; `wrongOrder` only with five sent entries and no drop (no run of this ticket landed there)
  - `[low]` `[patch]` (EC) any `textInsertDropped` counted as `foregroundLost` — real: only `foregroundMismatch`; other reasons are `sendFailed`
  - `[low]` `[patch]` (EC) `FailureContext` built eagerly — same patch as the BH row
  - `[medium]` `[patch]` (EC) claim: one Alt tap, in fact up to ~200 — same patch as the attempts 1-3 limit; the plan text now says at most 3
  - `[low]` `[patch]` (EC) claim: `wrongOrder` needs five sent entries, the code did not check — same patch as the class split
  - `[medium]` `[patch]` (EC) claim: no key to a person's window while `TapAlt` sends Alt to the foreground — same patch as the BH Alt row: Notepad of the person excluded, other foreground windows get at most 3 Alt taps, the plan Boundaries concern Notepad tabs and documents
  - `[low]` `[reject]` (VG) `TapAlt` sends a key into another application (other finding) — same as the Alt rows; documented, bounded, no harm seen
  - `[low]` `[patch]` (VG) `int.Parse` and unset OUT in the measurement (other finding) — same patch as the parse row
  - `[low]` `[patch]` (VG) plan `Auto Run Result` still says ready-for-dev (other finding) — patched at finalize
  - `[low]` `[patch]` (VG) data only in %TEMP% (other finding) — same patch as the repo folder with driver and data
  - `[low]` `[reject]` (IA) reading R1 (order defect) versus the diff fixing the foreground take of the rig — intended: the spike reports the cause; the measurement of the order surface (500 series) is the evidence for R1 and R3
  - `[low]` `[reject]` (IA) the 8.25 group failure is inferred, no original log — documented as inference in the Notes and DW-301
  - `[low]` `[reject]` (IA) measurement only on Notepad, DW-251 modelled by a Shift tap, dropped-on-foreground-loss filed as environmental (DW-310) — DW-248 stays open for Plex and Moonlight; the model's limits are in DW-251; the dropped class is documented in DW-310; none is caused by this change

## Design Notes

Wynik pomiaru (Dev 10.8): hipotezy (a)-(d) odrzucone jako przyczyna porażki testu; żadna zła kolejność nie wystąpiła w 500 seriach ani w 85 przebiegach testu. Przyczyna była poza hipotezami: przejęcie foreground przez `ForegroundHelper.Take` w `Open` (patrz Implementation Notes). Hipotezy poniżej zostają jako zapis założeń planu.

Hipotezy z kodu (do potwierdzenia albo odrzucenia pomiarem, nie przesądzone): (a) świeże okno Notatnika po `Open` jeszcze przywraca karty osoby i tłumaczy wiadomości wolniej niż 10 ms, a Notatnik czyta znak pakietu Unicode przy tłumaczeniu (DW-247), więc zaległość daje podmianę; inne testy klasy używają `Step` i czekają na każdy klawisz, ten jeden nie; (b) brak hooka LL w teście zmienia rytm `SendInput` względem produktu (DW-247: bez hooka zostaje pierwszy znak, z hookiem ostatnie); (c) stan po poprzednim teście grupy (zamykane okno Notatnika, okno WPF `Topmost` z testu obcego okna) — 8.25 widziało porażkę w grupie 3/3, a sam test w pełnym `dotnet test` rzadziej; (d) DW-251 w teście nie działa bez sztucznego drugiego wątku (M7). Odróżnienie wady testu od produktu: produkt wysyła do okna, które stoi na pierwszym planie od dawna i ma hook `InputHub`, ale zaległość mu się zdarza (`WindowOskPort.Drain`), więc porażka przy rozgrzanym oknie z hookiem jest wadą produktu, a porażka znikająca po samej rozgrzewce jest wadą testu.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów, 0 nowych ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą poza pominiętym pomiarem; wynik testu-przedmiotu zapisany jako dowód (nie bramka); każdy inny padający test blokuje (nazwa i 3 powtórzenia).
- `git diff 7923629c23b360a9a31e76dee0440f0f2c3c15fb --stat -- src/ tools/ _bmad/custom/` -- expected: puste.
- macierz pomiaru M0-M8 (zadanie 2) -- expected: liczby w Implementation Notes.

**E2E (fp-e2e stage):**
- Na końcowym HEAD, UM760: test-przedmiot sam ×20 z rzędu (`dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"`, w wyjściu dokładnie 1 test na przebieg) i grupa klasy `ForegroundTextSinkNotepadTests` ×3, w warunku, który odtwarzał porażkę (z obciążeniem, jeśli tak odtwarzała). Zapis w `## E2E checks`: liczby przebiegów i porażek, treść porażek, wersja Notatnika. Werdykt: `pass` przy 20/20 i 3/3 (werdykt „wada testu” albo „brak odtworzenia”); przy werdykcie „wada produktu” `not-applicable` dla 20 z rzędu z powodem „poprawka w 10.9, DW-301”, z zapisanym odsetkiem porażek zgodnym z pomiarem. Aplikacji MediaStation nie uruchamia się; żywych kontroli `tools/check-*` brak.

## Auto Run Result

Status: built (Dev 10.8, 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Route `full`, review `thorough` (cztery soczewki, 34 ustaleń, wszystkie w `## Review Triage Log`).

**Zmiana.** Spike zmierzył na UM760, że porażka testu nie jest złą kolejnością znaków (0 z 500 serii pomiaru w odstępach 0-40 ms, z hookiem, obciążeniem, drugim wątkiem i 3 s odczekania; 0 z 85 przebiegów testu po poprawce). Przyczyną jest `ForegroundHelper.Take` w `NotepadWindow.Open`, który nie przejmuje foreground od okna Nimbalyst (20 s; sam test padał w 29 z 31 przebiegów, bo bywa pierwszy w procesie; w grupie pada pierwszy test klasy). Poprawka tylko w teście: stuknięcie Alt przed próbami 2-4, nie przy Notatniku osoby. Decyzja i zalecenia dla 10.9 w Notes epiki, w DW-301/DW-247/DW-251 i nowy DW-310 (foreground utracony po przejęciu).

**Pliki.**
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs`: poprawka `Take` (Alt), diagnostyka porażek (`FailureContext`, `Diagnose`), `Open(settle)`, `SinceForeground`, `Version`, pomiar opt-in `Dw301_burst_measurement_opt_in`.
- `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md`: dwa wpisy Notes (diagnoza; wniosek dla 10.9).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: Update DW-301 (status zostaje `open` do zielonego E2E 10.8), DW-247, DW-251; nowy DW-310.
- `.../tickets/spike-diagnoza-dw-301-pomiar/`: sterownik `run-matrix.sh`, dane serii JSONL, README.
- ten plan: Implementation Notes z macierzą M0-M8.

**Przegląd.** 34 ustalenia (medium 11, low 23, high 0): patch 28, reject 6 (wybór próby i brak testu jednostkowego `Take`, wynik `SendInput` stuknięcia Alt, uwaga o kluczu do obcego okna powtórzona przez Verification Gap, trzy opisowe uwagi Intent Alignment). Poprawki: leniwe komunikaty, limit 3 stuknięć Alt i pominięcie Notatnika osoby, klasy wyników pomiaru (`sinkIncomplete`, `sendFailed`), `try/finally` drugiego wątku, walidacja zmiennych, dane i sterownik w repo, rozbicie Notes, DW-310 `medium`. Odroczone: brak (`deferred: []`).

**Weryfikacja.** `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń. Pełne `dotnet test` po poprawkach przeglądu: 4144 testy, 4143 zielone, 1 pominięty (pomiar opt-in), test-przedmiot zielony; wcześniej M0 5 razy po 4144 zielone. Po poprawkach przeglądu: test-przedmiot sam 30/30, grupa klasy 10/10 (test-przedmiot 10/10), pomiar M3a 50/50 `ok`. `git diff 7923629 -- src/ tools/ _bmad/custom/` pusty. Nie biegło: 20 z rzędu i grupa 3 razy na końcowym HEAD (to E2E).

**Follow-up review recommended: true.** Powód: co najmniej dwa wpisy `medium` zostały załatane w tym przebiegu (11 wierszy, w tym Alt w obcym oknie i leniwy `Diagnose`), a poprawki `Take` (limit stuknięć Alt, pominięcie Notatnika osoby, `IsNotepadProcess`) i klasy wyników pomiaru powstały po przeglądzie, więc ich nie oglądała żadna niezależna soczewka; zweryfikowane tylko 90 przebiegami na UM760 (30 + 10 grupy + 50 serii). Załatane: medium 11, low 17 (wg wierszy dziennika).

**Ryzyka resztkowe.** (1) Stuknięcie Alt trafia do okna, które trzyma foreground (inny program niż Notatnik), do 3 razy na jedno przejęcie (`Take`, czyli na każde `NotepadWindow.Open`: grupa klasy do 15, pomiar do 3 na serię), tylko gdy pierwsza próba przejęcia zawiodła. (2) Foreground utracony po przejęciu (DW-310) zostaje i bywa przyczyną rzadkiej porażki innego testu klasy (1 z 20 przebiegów grupy). (3) Pomiar dotyczy Notatnika 11.2609.11.0; Plex i Moonlight (DW-248) bez pomiaru. (4) Porażka z 8.25 jest przypisana pierwszemu testowi grupy z wnioskowania, bez logu.

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), Notatnik `Microsoft.WindowsNotepad` 11.2609.11.0, HEAD `6aafef705d9c975b6fbe30f5ca1eab071332b1fb`, 2026-11-24. Budowa `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń. Ścieżka aplikacji MediaStation nie wystąpiła: spike nie ma żywej kontroli aplikacji (brak `tools/check-*` w `verify`), więc nie uruchamiano aplikacji, Edge'a ani konta Netflix. Przebiegi bez obciążenia (z obciążeniem 30/30 już w M2b). Logi: `%TEMP%\e2e108\` i `/tmp/e2e108` (poza repo).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Test-przedmiot sam ×20 z rzędu, dokładnie 1 test na przebieg | `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"` | pass: 20/20, exit 0, 0 porażek, w każdym wyjściu "zakończone powodzeniem: 1" | single-1..20.log |
| Grupa klasy `ForegroundTextSinkNotepadTests` ×3 | tak samo, filtr `FullyQualifiedName~ForegroundTextSinkNotepadTests` | pass: 3/3, exit 0, każdy przebieg 5 zielonych i 1 pominięty (`Dw301_burst_measurement_opt_in`), 0 porażek | group-1..3.log |
| Pełne `dotnet test` ×1 | `dotnet test --no-build` | pass: 4144 testy, 4143 zielone, 1 pominięty (pomiar opt-in), 0 niepowodzeń | full.log |
| `src/`, `tools/`, `_bmad/custom/` bez zmian | `git diff 7923629 --stat -- src/ tools/ _bmad/custom/` | pass: puste | – |

Porażka "foreground utracony" (DW-310) nie wystąpiła w żadnym przebiegu, więc nie było powtórek.

E2E verdict: pass

Powtórka E2E na końcowym HEAD `4899af7` (po przeglądzie, zmiana tylko w `tests/` i dokumentach; `git diff 7923629 -- src/ tools/ _bmad/custom/` puste), Ticket lead, 2026-11-25, UM760: test-przedmiot sam 20/20, grupa klasy 3/3, pełne `dotnet test` zielone (exit 0); DW-310 nie wystąpiło. DW-301 `done`.

## Independent review

Review 10.8 (`bmad-review`, przegląd pełny), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Treść: diff `master...ticket/10.8-diagnoza-dw-301-seria-sendinput-do-notatnika-gubi` (HEAD 43a46f8, bez plików `*.jsonl` z danymi), klasa `code`; soczewki Adversarial (ADV, 17 ustaleń), Edge-Case Hunter (EC, 17, z tym planem jako `claims`) i Verification Gap (VG, 4); Structure i Prose nie biegły (stosują się tylko do `docs`). `also_consider`: ryzyka z `## Auto Run Result` (poprawki `Take` po przeglądzie, klasy pomiaru). Sekcji przeglądu tego planu nie brano za dowód. Razem 38 ustaleń: patch 29, defer 3 (jeden wpis DW-311), reject 6. Ustalenia kilku soczewek o tym samym miejscu są zebrane w jednym wierszu z listą soczewek (zbieżność to sygnał).

### Triage

- `[patch]` (ADV, EC, EC claim) limit stuknięć Alt liczył próby, nie stuknięcia: gdy w próbach 1-3 foreground miał Notatnik, Alt nie szedł już nigdy. Teraz licznik `taps` i reguła `ShouldTapAlt(attempt, taps, foregroundIsNotepad)`: od próby 1, najwyżej 3 stuknięcia na jedno `Take`.
- `[patch]` (ADV, EC, EC claim) foreground był czytany na początku iteracji, a Alt szedł po `ShowWindowAsync` i przyłączeniu wątku. Teraz `GetForegroundWindow` jest czytany ponownie tuż przed stuknięciem; komentarz mówi wprost, że to best effort (foreground może się zmienić między odczytem a `SendInput`).
- `[patch]` (VG) reguła stuknięcia nie miała testu: `ShouldTapAlt` jest czystą funkcją z `[Theory]` bez pulpitu (8 przypadków: próba 0, limit 3, Notatnik).
- `[patch]` (VG, EC, EC claim, ADV) `Diagnose`: `Process.GetProcessById(0)` na Windows nie rzuca, tylko zwraca proces Idle, więc gałąź `none` z poprzedniego przeglądu była martwa. Pid 0 jest teraz sprawdzany przed wywołaniem.
- `[patch]` (VG) klasy pomiaru nie miały testu: `ClassifyBurst(BurstObservation)` jest czystą funkcją z `[Theory]` bez pulpitu (11 przypadków).
- `[patch]` (ADV) upuszczenie ukryte przez tekst (`ł` i kasowanie upuszczone, a w dokumencie i tak `acź`) dawało `ok`. Teraz upuszczenie wygrywa z tekstem, a mniej niż 5 wpisów `foregroundTextSent` to `sinkIncomplete`. Sprawdzone na danych w repo: 0 takich serii w 500 (498× pięć `foregroundTextSent`, 2× pięć `foregroundMismatch`).
- `[patch]` (ADV, EC claim) `wrongOrder` jako reszta obejmował wolne dotarcie i inne wpisy. Teraz wymaga 5 wysłanych wpisów, a dotarcie w 3-10 s to `slowArrival`.
- `[patch]` (EC) gdy aktywna przestała być własna karta, tekst był pusty i wynik `wrongOrder`. Nowa klasa `ownTabLost` (stan odczytany zaraz po czekaniu).
- `[patch]` (EC) foreground utracony po bramce sinka, przed dostarczeniem: nowa klasa `foregroundLostAfterSend` i pole `stillForeground`.
- `[patch]` (EC) porażka `AssertOwnDocumentIsActive` w `Open` była klasyfikowana jako `noWindow`. Nowa klasa `ownTabNotActive`.
- `[patch]` (EC) katalog `MEDIASTATION_DW301_OUT` nie istnieje albo ścieżka jest względna: `Path.GetFullPath` i `Directory.CreateDirectory`.
- `[patch]` (EC, ADV) drugi wątek niezatrzymany w 2 s stukałby Shift w kolejne serie. Nowe pole `secondJoined`; komórka zatrzymuje się asercją po zapisie linii.
- `[patch]` (ADV) w teście-przedmiocie upuszczenie przez sink (DW-310) padało na `Assert.All` bez kontekstu. Nowa osobna asercja „the sink dropped … (foregroundMismatch … DW-310)” z `FailureContext`, przed asercją kolejności.
- `[patch]` (ADV) reguła ponowienia Build leada („komunikat o foreground”) pasowała też do porażki kolejności, bo `FailureContext` zawiera słowo foreground. Zawężona w DW-310 i w Notes epiki do „could not be put in the foreground”, „is not the foreground” i „the sink dropped … foregroundMismatch”; nigdy przy „does not hold the burst in order”. Gdzie ta reguła ma się znaleźć: Open w handoffie.
- `[patch]` (ADV) objaw z 8.25 (test-przedmiot pada w grupie) nie został odtworzony: Update DW-301 z warunkiem ponownego otwarcia.
- `[patch]` (ADV) pochodzenie danych: M3b-M8 biegły na pierwszej wersji `Take` i wcześniejszym klasyfikatorze, a liczby „przed” nie mają archiwum w repo. Rewizja i brak archiwum są zapisane w `### Macierz pomiaru` i w `Implementation Notes`; przeliczenie z surowych wpisów daje te same klasy.
- `[patch]` (ADV, EC) `run-matrix.sh`: ścieżka worktree na sztywno, nagłówek „kept outside the repo”, polskie wyjście konsoli, pomijany kod wyjścia pomiaru, przebieg z samymi pominiętymi testami liczony jako zielony. Teraz `cd "$(git rev-parse --show-toplevel)"`, nagłówek i README opisują zależność od języka i od pominięć, a komórka pomiaru z kodem wyjścia różnym od 0 albo ze złą liczbą linii dostaje `MISMATCH`. Wykrywania pominięć z wyjścia nie dodano: jest zapis w README zamiast zgadywania formatu.
- `[patch]` (EC claim) „do 3 razy na uruchomienie testu”: limit jest na jedno `Take`, czyli grupa klasy do 15 stuknięć, pomiar do 3 na serię (`## Auto Run Result`, ryzyko 1).
- `[patch]` (VG, EC claim) komentarz „never to a Notepad of the person” mówi teraz, że pominięcie obejmuje każdy proces `Notepad` (także własny testu) i że to best effort.
- `[defer]` DW-311 (ADV, EC) Notatnik osoby trzyma foreground: Alt jest pominięty i wraca porażka 20 s. Nie zmierzone; `Diagnose` nazywa proces `Notepad`; granica planu zabrania klawisza do Notatnika osoby.
- `[defer]` DW-311 (VG) `IsNotepadProcess` nie odróżnia własnego Notatnika testu, więc `Take(foreignHwnd)` w teście obcego okna nie ma odblokowania. Test obcego okna nie padł w ponad 40 przebiegach grupy; ten sam wpis.
- `[reject]` (ADV) Alt miałby docierać po `SetForegroundWindow` do własnego Notatnika i włączać tryb klawiszy dostępu. Przed poprawką test sam padał na przejęciu w 29 z 31 przebiegów, po niej 0 porażek w 30 + 30 + 20 (E2E) + 20 (ten przegląd) przebiegach i 0 złej kolejności w 530 seriach. Alt w Notatniku zamieniłby `a` z serii w skrót menu i test by padł.
- `[reject]` (ADV) brak zapisu, czy w zielonych przebiegach biegła ścieżka Alt. Dowodem jest kontrast w tych samych warunkach (29/31 porażek przed, 0/30 po); licznik w wyjściu testu niczego by nie bramkował.
- `[reject]` (ADV) Alt do Edge, Moonlighta albo MediaStation w czasie żywej kontroli. Klasa i tak przejmuje foreground od każdego okna (tak było przed 10.8), więc nie może biec obok żywej kontroli (AGENTS.md: jedna sesja na żywej maszynie); Alt nie dodaje nowej kategorii konfliktu.
- `[reject]` (ADV) DW-301 zostaje `open` mimo zielonego E2E, a E2E biegło bez obciążenia. Zamknięcie należy do Ticket leada (tak mówi Update DW-301); porażka przed poprawką odtwarzała się bez obciążenia (M2a przed: 29/31), więc E2E biegło w warunku, który ją odtwarzał.
- `[reject]` (ADV) `MEDIASTATION_DW301_RUNS` pozostawione w powłoce uruchomi pomiar w kontroli scalenia. Sterownik zeruje te zmienne, a bez `MEDIASTATION_DW301_OUT` pomiar pada asercją, więc nie przejdzie po cichu; trwa minuty i widać go w wyniku.
- `[reject]` (EC) wynik `SendInput` stuknięcia Alt nie trafia do `Diagnose`. Powtórzone odrzucenie z poprzedniego przeglądu: zablokowane `SendInput` (UIPI) oznacza podwyższone okno w foreground, a `Diagnose` podaje jego klasę i proces.

### Weryfikacja po poprawkach (UM760, MEDIASTATION, F7BSI, EliteMini Series, 2026-11-25)

- `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń.
- Nowe testy bez pulpitu (`The_alt_tap_of_the_take_…`, `A_burst_of_the_measurement_is_classed_…`): 19/19.
- `verify` wpisu 8: test-przedmiot sam 20 razy z rzędu (`--filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"`, 1 test na przebieg): 20/20, 0 pominięć. Zapis w Notes epiki i w DW-301 jest (Dev 10.8) i ma Update z Review 10.8.
- Grupa klasy `ForegroundTextSinkNotepadTests` 3 razy: 3/3 (po 25 testów, 0 porażek, 1 pominięty pomiar opt-in).
- Pomiar opt-in na kodzie po poprawkach: R1 (domyślny) 20 serii, wszystkie `ok`; R2 (hook i drugi wątek `VK_SHIFT`) 10 serii, wszystkie `ok`, wszędzie `secondJoined: true`; kod wyjścia 0, liczba linii się zgadza.
- `merge_checks`: `dotnet test` (całe rozwiązanie): 4163 testy, 4162 zielone, 0 porażek, 1 pominięty (pomiar opt-in). Pozostałe wpisy nie dotyczą (bez zmian w `web/` i `tools/`).
- `git diff 7923629 --stat -- src/ tools/ _bmad/custom/ web/`: puste, więc E2E nie trzeba powtarzać (zmiany są tylko w teście, danych i dokumentach).
- Notatnika osoby nikt nie dotykał: test pracuje tylko na własnym pliku i własnej karcie (ta część się nie zmieniła).
