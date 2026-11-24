---
title: 'Diagnoza DW-301: seria SendInput do Notatnika gubi kolejność znaków także na master'
type: 'bugfix'
ticket: '8'
created: '2026-11-24'
status: 'ready-for-dev'
baseline_revision: '7923629c23b360a9a31e76dee0440f0f2c3c15fb'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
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
- [ ] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- (1) komunikat porażki testu-przedmiotu podaje treść własnego dokumentu (tylko tekst testu), wpisy logu sinka i czas od foreground do pierwszego wywołania; (2) dodać pomiar opt-in (pomijany `Assert.Skip`, gdy nie ma zmiennej `MEDIASTATION_DW301_RUNS`), który na tym samym rigu robi N przebiegów serii i dopisuje jedną linię JSON na przebieg (warunki, `ok`, treść własnego dokumentu, czasy, wpisy logu) do pliku z `MEDIASTATION_DW301_OUT`; warunki ze zmiennych: odstęp sinka (domyślnie 10 ms), hook LL tak/nie, rozgrzewka (jeden klawisz `Step` wpisany i skasowany przed serią) tak/nie, odczekanie po `Open` (domyślnie 500 ms), drugi wątek z `KeyInjector.TrySendKey(VK_SHIFT)` w trakcie serii (model DW-251) tak/nie -- powtarzalny pomiar, który 10.9 może użyć do sprawdzenia poprawki; nic nie zmienia zwykłego przebiegu poza jednym pominiętym testem.
- [ ] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/tickets/spike-diagnoza-dw-301-seria-sendinput-do-notatnika-gubi-kolejnosc-plan.md` (Implementation Notes; pliki JSONL pomiaru poza repo, w `%TEMP%`) -- macierz na UM760, liczby przebiegów co najmniej: M0 pełne `dotnet test` ×5; M1 grupa klasy `ForegroundTextSinkNotepadTests` ×10 bez obciążenia i ×10 z obciążeniem (warunek 8.25), z zapisaną kolejnością testów; M2 sam test ×30 bez obciążenia i ×30 z obciążeniem; M3 pomiar domyślny ×50 bez i ×50 z obciążeniem; M4 +hook ×50 z obciążeniem; M5 +hook +rozgrzewka ×50 z obciążeniem; M6 odstępy 0, 2, 20, 40 ms ×30 każdy (z hookiem, z obciążeniem; z rozgrzewką i bez, jeśli M4 i M5 się różnią); M7 drugi wątek ×30; M8 odczekanie 3000 ms ×30. Obciążenie = `dotnet test tests/MediaStation.Core.Tests --no-build` w pętli równolegle. Gdy żadna komórka nie odtwarza: jeszcze M1 ×20 z obciążeniem, potem wynik „brak odtworzenia”. Każda porażka: klasa (zła kolejność / foreground utracony / brak okna) i treść.
- [ ] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- tylko przy werdykcie „wada testu”: poprawka rigu testu-przedmiotu tak, by usunąć warunek, którego produkt nie ma (wskazany pomiarem), bez zmiany asercji `acź` i bez zmiany `minGap` produktu -- wiersz 1 macierzy I/O.
- [ ] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` -- wpis Notes „Decision (2026-11-24 (auto), Dev 10.8, ran on UM760 …)”: przyczyna, pomiar (liczby z macierzy, odsetek złej kolejności, odstęp, wersja Notatnika), decyzja (poprawka testu / produktu w 10.9 / brak odtworzenia), zalecana poprawka dla 10.9 z odstępem z M6, czy DW-251 wpływa (M7), flaga DW-249 dla Winstona tylko, gdy pomiar jej wymaga; fakt o `LiveDesktop` i `merge_checks`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update DW-301 z tym samym wynikiem i statusem (`done` tylko przy poprawce testu i 20/20; inaczej `open`, właściciel 10.9 albo warunek ponownego otwarcia); krótkie Update DW-247 (margines odstępu z M6) i DW-251 (wynik M7); nowe DW od DW-310 tylko dla ustalenia bez wpisu.

**Acceptance Criteria:**
- Given gałąź na UM760, when Dev skończy pomiar, then Implementation Notes mają tabelę macierzy M0-M8 z liczbą przebiegów i porażek na komórkę, klasą i treścią każdej porażki, wersją Notatnika i kolejnością testów grupy M1.
- Given zapis w Notes epiki i w DW-301, when czyta je 10.9, then wskazują jedną decyzję zgodną z macierzą I/O i (dla wady produktu) konkretny odstęp albo scalanie z liczbami z M6.
- Given zwykłe `dotnet test` (bez `MEDIASTATION_DW301_RUNS`), when biegnie, then pomiar jest pominięty, każdy inny test przechodzi, a `git diff 7923629 -- src/` jest pusty.
- Given werdykt „wada testu”, when test-przedmiot biegnie 20 razy z rzędu sam i 3 razy w grupie klasy w warunku, który odtwarzał porażkę, then 20/20 i 3/3 bez porażki.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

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

Status: ready-for-dev (halt after planning, 2026-11-24 (auto), Plan 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Route `full` (pinned), risk `high` (z wpisu), warning `oversized` (macierz pomiaru i reguły decyzji spike'a). Baseline 7923629c23b360a9a31e76dee0440f0f2c3c15fb; kod niezmieniony.
